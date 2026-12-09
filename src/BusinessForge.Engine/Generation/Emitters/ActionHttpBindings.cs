using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Projects typed custom actions into a fail-closed HTTP binding plan (no route activation by default).
/// Replaces scripts/action_http_bindings.py.
/// </summary>
public static partial class ActionHttpBindings
{
    [GeneratedRegex(@"\{[^{}]+\}", RegexOptions.CultureInvariant)]
    private static partial Regex SlotRegex();

    [GeneratedRegex(@"\A(?<head>/api(?:/[A-Za-z0-9_-]+)*)/(?<key>\{[A-Za-z][A-Za-z0-9_]*\})/(?<tail>[A-Za-z0-9_-]+)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ActionRouteRegex();

    private static string RouteShape(string route) =>
        SlotRegex().Replace(route, "{}").TrimEnd('/').ToLowerInvariant();

    public static List<JsonObject> CompileActionRoutes(
        JsonObject ir,
        IReadOnlyList<JsonObject> actions,
        IReadOnlyList<string> enabled,
        IReadOnlyList<JsonObject> occupied)
    {
        if (enabled.Count == 0) return [];
        if (enabled.Distinct(StringComparer.Ordinal).Count() != enabled.Count)
            throw new InvalidOperationException("Duplicate custom action activation");

        var features = (ir["features"] as JsonArray ?? []).OfType<JsonObject>().ToDictionary(f => f["id"]!.GetValue<string>(), StringComparer.Ordinal);
        var byId = actions.ToDictionary(a => a["featureId"]!.GetValue<string>(), StringComparer.Ordinal);
        var operations = occupied.Select(o => o["operationId"]!.GetValue<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var routes = occupied.Select(o => RouteShape(o["path"]!.GetValue<string>())).ToHashSet(StringComparer.Ordinal);
        var result = new List<JsonObject>();

        foreach (var fid in enabled.OrderBy(e => e, StringComparer.Ordinal))
        {
            void Reject(string reason) => throw new InvalidOperationException($"{fid}: {reason}");
            if (!byId.TryGetValue(fid, out var action) || !features.TryGetValue(fid, out var feature))
            {
                Reject("activation is not a known compiled custom action");
                return [];
            }

            var api = action["api"]?.AsObject() ?? new JsonObject();
            var route = api["path"]?.GetValue<string>() ?? "";
            var op = api["operationId"]?.GetValue<string>() ?? "";
            var match = ActionRouteRegex().Match(route);
            if (!match.Success || api["method"]?.GetValue<string>() != "POST"
                || feature["scope"]?.GetValue<string>() != "workspace"
                || feature["sideEffect"]?.GetValue<string>() != "write"
                || operations.Contains(op) || routes.Contains(RouteShape(route)))
            {
                Reject("HTTP actions require a unique explicit POST with a UUID route key in workspace scope");
            }

            var routeKey = match.Groups["key"].Value[1..^1];
            var requestKey = RuntimeTypes.Pascal(routeKey);
            var inputs = (action["input"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            var paramMap = inputs.ToDictionary(i => i["name"]!.GetValue<string>(), i => i["type"]!.GetValue<string>(), StringComparer.Ordinal);
            if (!paramMap.TryGetValue(requestKey, out var rType) || rType != "Guid")
                Reject("the route key must be a required Guid in the typed request");
            if ((action["unsupportedInvariantRuleIds"] as JsonArray)?.Count > 0
                || (action["invariantGateRequired"]?.GetValue<bool>() == true && ((action["invariantRules"] as JsonArray)?.Count ?? 0) == 0))
                Reject("every required invariant needs an executable binding before HTTP activation");

            var grants = (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>()
                .SelectMany(m => (m["grants"] as JsonArray ?? []).OfType<JsonObject>()
                    .Where(g => g["featureId"]?.GetValue<string>() == fid && g["action"]?.GetValue<string>() == "Execute" && g["scopeKind"]?.GetValue<string>() == "workspace")
                    .Select(_ => m["roleId"]!.GetValue<string>()))
                .Distinct(StringComparer.Ordinal).OrderBy(r => r, StringComparer.Ordinal).ToList();
            if (grants.Count == 0) Reject("workspace Execute permission must be declared for this action");

            var body = inputs.Where(i => i["name"]!.GetValue<string>() != requestKey).ToList();
            if (body.Count == 0 || body.Any(i => i["type"]!.GetValue<string>() is not ("Guid" or "string")))
                Reject("action HTTP body requires supported, required scalar fields (UUID or string)");

            operations.Add(op);
            routes.Add(RouteShape(route));
            result.Add(new JsonObject
            {
                ["featureId"] = fid,
                ["operationId"] = op,
                ["path"] = route,
                ["routePattern"] = $"{match.Groups["head"].Value}/{{{routeKey}:guid}}/{match.Groups["tail"].Value}",
                ["routeParameter"] = routeKey,
                ["requestKey"] = requestKey,
                ["workspaceRoles"] = new JsonArray(grants.Select(g => JsonValue.Create(g)).ToArray()),
                ["requestType"] = action["requestType"]!.GetValue<string>(),
                ["responseType"] = action["responseType"]!.GetValue<string>(),
                ["handlerInterface"] = action["handlerInterface"]!.GetValue<string>(),
                ["readinessVerifier"] = action["readinessVerifier"]!.GetValue<string>(),
                ["bodyFields"] = new JsonArray(body.Select(b => b.DeepClone()).ToArray()),
                ["requestFields"] = new JsonArray(inputs.Select(i => JsonValue.Create(i["name"]!.GetValue<string>())).ToArray())
            });
        }
        return result;
    }

    public static string AppendActionEndpoints(string registration, IReadOnlyList<JsonObject> bindings, string repoRoot)
    {
        if (bindings.Count == 0) return registration;
        var templateText = File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/BusinessActionEndpoints.cs.txt"));
        var parts = templateText.Split("// @BODY@@\n", 2, StringSplitOptions.None);
        var usings = parts[0];
        var template = parts[1];

        var preflight = new List<string>();
        var mappings = new List<string>();
        var bodies = new List<string>();
        foreach (var b in bindings)
        {
            var req = b["requestType"]!.GetValue<string>();
            var resp = b["responseType"]!.GetValue<string>();
            var dto = req + "HttpBody";
            var bodyFields = (b["bodyFields"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            var fieldArgs = string.Join(", ", bodyFields.Select(f => $"[property: JsonRequired] {f["type"]!.GetValue<string>()} {f["name"]!.GetValue<string>()}"));
            bodies.Add($"    private sealed record {dto}({fieldArgs});");
            var rk = b["requestKey"]!.GetValue<string>();
            var args = string.Join(", ", (b["requestFields"] as JsonArray ?? []).Select(f => f!.GetValue<string>() == rk ? "id" : "body." + f.GetValue<string>()));
            var invalid = string.Join(" || ", bodyFields.Select(f => f["type"]!.GetValue<string>() == "Guid" ? $"body.{f["name"]!.GetValue<string>()} == Guid.Empty" : $"body.{f["name"]!.GetValue<string>()} is null"));
            var roles = string.Join(", ", (b["workspaceRoles"] as JsonArray ?? []).Select(r => RuntimeTypes.Literal(r!.GetValue<string>())));
            preflight.Add($"        app.Services.{b["readinessVerifier"]!.GetValue<string>()}();");
            mappings.AddRange([
                $"        app.MapPost({RuntimeTypes.Literal(b["routePattern"]!.GetValue<string>())}, (HttpContext http, CancellationToken ct) =>",
                $"            Invoke<{dto}, {req}, {resp}>(http, workspace,",
                $"                RouteKey(http, {RuntimeTypes.Literal(b["routeParameter"]!.GetValue<string>())}),",
                $"                {RuntimeTypes.Literal(b["featureId"]!.GetValue<string>())}, [{roles}],",
                $"                (id, body) => {invalid} ? null : new {req}({args}), ct))",
                $"            .WithName({RuntimeTypes.Literal(b["operationId"]!.GetValue<string>())}).RequireAuthorization();"
            ]);
        }

        var splitIdx = registration.IndexOf("using System;", StringComparison.Ordinal);
        var preamble = registration[..splitIdx];
        var rest = registration[(splitIdx + "using System;".Length)..];
        return preamble + "#nullable enable\n" + usings + "using System;\nusing System.Threading;\nusing System.Threading.Tasks;" + rest
            + template.Replace("@@preflight@@", string.Join("\n", preflight), StringComparison.Ordinal)
                      .Replace("@@mappings@@", string.Join("\n", mappings), StringComparison.Ordinal)
                      .Replace("@@bodies@@", string.Join("\n", bodies), StringComparison.Ordinal);
    }

    public static List<JsonObject> EmitActionWeb(
        string stageDir,
        string webProject,
        JsonObject ir,
        IReadOnlyList<JsonObject> actions,
        IReadOnlyList<string> enabled,
        IReadOnlyList<JsonObject> generated,
        IReadOnlyList<(string Method, string Path, string OperationId, string Grant, string[] Steps)> crmCrudSpecs,
        bool hasQueries,
        string repoRoot,
        string efSource = "")
    {
        if (enabled.Distinct(StringComparer.Ordinal).Count() != enabled.Count)
            throw new InvalidOperationException("Duplicate custom action activation");

        var occupied = generated.Select(g => g.DeepClone().AsObject()).ToList();
        foreach (var s in crmCrudSpecs) occupied.Add(new JsonObject { ["path"] = s.Path, ["operationId"] = s.OperationId });

        var assignment = enabled.Contains("CRM.LEADS.ASSIGN", StringComparer.Ordinal);
        JsonObject? dedicated = null;
        if (assignment)
        {
            dedicated = BindWorkspaceAssignment(ir, actions, occupied, efSource);
            if (!hasQueries) throw new InvalidOperationException("The workspace assignment requires the CRM workspace host");
            occupied.Add(dedicated.DeepClone().AsObject());
            occupied.Add(new JsonObject { ["path"] = dedicated["versionPath"]!.GetValue<string>(), ["operationId"] = "crm_leads_assignment_version" });
        }

        var routes = CompileActionRoutes(ir, actions, enabled.Where(id => id != "CRM.LEADS.ASSIGN").ToArray(), occupied);
        if (actions.Count > 0)
        {
            var reg = AppendActionEndpoints(RuntimeGeneration.EmitActionRegistration(actions), routes, repoRoot);
            if (dedicated is not null)
            {
                var tmpl = File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/CrmWorkspaceAssignment.cs.txt"));
                var parts = tmpl.Split("// @BODY@@\n", 2, StringSplitOptions.None);
                var sIdx = reg.IndexOf("using System;", StringComparison.Ordinal);
                var before = reg[..sIdx];
                var after = reg[(sIdx + "using System;".Length)..];
                if (routes.Count == 0) before += "#nullable enable\n";
                var nl = before.IndexOf('\n');
                var firstLine = nl >= 0 ? before[..nl] : before;
                var restBefore = nl >= 0 ? before[(nl + 1)..] : "";
                reg = firstLine + "\n" + restBefore + parts[0] + "using System;" + after + parts[1];
                var seen = new HashSet<string>(StringComparer.Ordinal);
                reg = string.Join("\n", reg.Split('\n').Where(l => !l.StartsWith("using ", StringComparison.Ordinal) || seen.Add(l)));
            }
            GenerationArtifacts.Write(stageDir, "src/App.Web/BusinessActionHandlerRegistration.g.cs", reg);
        }

        if (hasQueries || routes.Count > 0)
            GenerationArtifacts.AddPackage(webProject, "Microsoft.AspNetCore.Authentication.JwtBearer", "10.0.0");

        GenerationArtifacts.Write(stageDir, "src/App.Web/Program.cs", RuntimeProgramEmitter.EmitProgram(
            ir["projectId"]!.GetValue<string>(), hasQueries, actions.Count > 0, routes.Count > 0, assignment));

        if (dedicated is not null) routes.Add(dedicated);
        return routes;
    }

    private static JsonObject BindWorkspaceAssignment(JsonObject ir, IReadOnlyList<JsonObject> actions, List<JsonObject> occupied, string efSource)
    {
        const string fid = "CRM.LEADS.ASSIGN";
        var feature = (ir["features"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(f => f["id"]?.GetValue<string>() == fid) ?? new JsonObject();
        var action = actions.FirstOrDefault(a => a["featureId"]?.GetValue<string>() == fid) ?? new JsonObject();
        const string path = "/api/leads/{leadId}/assign";
        const string op = "crm_leads_assign";
        var wsSteps = new[] { "authorize", "validate", "check-workspace-membership", "save", "background:Notify" };
        var fSteps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>() ?? "").ToArray() ?? [];
        var api = action["api"]?.AsObject() ?? new JsonObject();
        var editorRoles = (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany(m => (m["grants"] as JsonArray ?? []).OfType<JsonObject>()
                .Where(g => g["featureId"]?.GetValue<string>() == fid && g["action"]?.GetValue<string>() == "Execute" && g["scopeKind"]?.GetValue<string>() == "workspace")
                .Select(_ => m["roleId"]!.GetValue<string>()))
            .ToHashSet(StringComparer.Ordinal);
        var unsup = (action["unsupportedInvariantRuleIds"] as JsonArray)?.Select(u => u!.GetValue<string>()).ToArray() ?? [];

        if (ir["projectId"]?.GetValue<string>() != "crm" || !fSteps.SequenceEqual(wsSteps)
            || api["path"]?.GetValue<string>() != path || api["operationId"]?.GetValue<string>() != op || api["method"]?.GetValue<string>() != "POST"
            || !editorRoles.SetEquals(["Editor"]) || !efSource.Contains("class AssignLeadPostgresStore(", StringComparison.Ordinal)
            || !unsup.SequenceEqual(["LEAD_AMOUNT_MIN"]) || ((action["invariantRules"] as JsonArray)?.Count ?? 0) > 0
            || occupied.Any(i => RouteShape(i["path"]!.GetValue<string>()) == RouteShape(path) || i["operationId"]!.GetValue<string>().Equals(op, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"{fid}: requires the reviewed workspace assignment, Editor Execute and transactional amount gate");

        const string versionRoute = "/api/leads/{leadId}/assignment-version";
        if (occupied.Any(i => RouteShape(i["path"]!.GetValue<string>()) == RouteShape(versionRoute)
            || i["operationId"]!.GetValue<string>().Equals("crm_leads_assignment_version", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"{fid}: assignment version route collision");

        return new JsonObject
        {
            ["featureId"] = fid,
            ["operationId"] = op,
            ["path"] = path,
            ["versionPath"] = versionRoute,
            ["workspaceRoles"] = new JsonArray("Editor"),
            ["versionHeader"] = "If-Match",
            ["directory"] = "ControlApi"
        };
    }

    public static void AddWorkspaceAssignmentOpenApi(JsonObject spec, IReadOnlyList<JsonObject> routes)
    {
        var binding = routes.FirstOrDefault(r => r["directory"]?.GetValue<string>() == "ControlApi");
        if (binding is null) return;

        var uuid = new JsonObject { ["type"] = "string", ["format"] = "uuid" };
        var key = new JsonObject { ["name"] = "leadId", ["in"] = "path", ["required"] = true, ["schema"] = uuid.DeepClone() };
        var defaults = new Dictionary<string, string>
        {
            ["400"] = "Invalid request", ["401"] = "ControlApi login required", ["403"] = "Editor workspace access required",
            ["404"] = "Lead not found", ["422"] = "Owner is not eligible", ["503"] = "Directory or persistence unavailable"
        };
        var paths = spec["paths"]!.AsObject();
        var verResp = new JsonObject { ["204"] = new JsonObject { ["description"] = "Success", ["headers"] = new JsonObject { ["ETag"] = new JsonObject { ["schema"] = new JsonObject { ["type"] = "string" } } } } };
        foreach (var (c, d) in defaults) verResp[c] = new JsonObject { ["description"] = d };
        paths[binding["versionPath"]!.GetValue<string>()] = new JsonObject
        {
            ["get"] = new JsonObject
            {
                ["operationId"] = "crm_leads_assignment_version",
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["parameters"] = new JsonArray(key.DeepClone(), new JsonObject { ["name"] = "ownerId", ["in"] = "query", ["required"] = true, ["schema"] = uuid.DeepClone() }),
                ["responses"] = verResp
            }
        };

        var postResp = verResp.DeepClone().AsObject();
        postResp["412"] = new JsonObject { ["description"] = "Stale version" };
        postResp["415"] = new JsonObject { ["description"] = "JSON required" };
        postResp["428"] = new JsonObject { ["description"] = "If-Match required" };
        paths[binding["path"]!.GetValue<string>()] = new JsonObject
        {
            ["post"] = new JsonObject
            {
                ["operationId"] = binding["operationId"]!.GetValue<string>(),
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["parameters"] = new JsonArray(key.DeepClone(), new JsonObject { ["name"] = "If-Match", ["in"] = "header", ["required"] = true, ["schema"] = new JsonObject { ["type"] = "string" } }),
                ["requestBody"] = new JsonObject
                {
                    ["required"] = true,
                    ["content"] = new JsonObject
                    {
                        ["application/json"] = new JsonObject
                        {
                            ["schema"] = new JsonObject
                            {
                                ["type"] = "object",
                                ["required"] = new JsonArray("ownerId"),
                                ["additionalProperties"] = false,
                                ["properties"] = new JsonObject { ["ownerId"] = uuid.DeepClone() }
                            }
                        }
                    }
                },
                ["responses"] = postResp
            }
        };
    }
}
