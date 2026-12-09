using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Compiles and emits explicitly granted generated HTTP query, detail, and Program.cs endpoints.
/// Replaces scripts/runtime_http.py.
/// </summary>
public static partial class RuntimeHttp
{
    [GeneratedRegex(@"\A/api(?:/[A-Za-z0-9_-]+)+\z", RegexOptions.CultureInvariant)]
    private static partial Regex QueryRouteRegex();

    [GeneratedRegex(@"\A(/api(?:/[A-Za-z0-9_-]+)+)/\{([A-Za-z_][A-Za-z0-9_]*)\}\z", RegexOptions.CultureInvariant)]
    private static partial Regex DetailRouteRegex();

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_.-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex OpIdRegex();

    public sealed record QueryCompilationResult(List<JsonObject> Items, List<JsonObject> Skipped);

    public static QueryCompilationResult CompileQueries(JsonObject ir)
    {
        var entities = (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(e => e["name"]!.GetValue<string>(), StringComparer.Ordinal);
        var queries = new List<JsonObject>();
        var skipped = new List<JsonObject>();
        var routes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var operations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var feature in (ir["features"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(f => f["id"]!.GetValue<string>(), StringComparer.Ordinal))
        {
            var fid = feature["id"]!.GetValue<string>();
            var entityId = feature["entityId"]?.GetValue<string>() ?? "";
            var api = feature["api"]?.AsObject() ?? new JsonObject();
            var output = (feature["output"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            var steps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>()).ToArray() ?? [];

            if (!entities.TryGetValue(entityId, out var entity)
                || feature["kind"]?.GetValue<string>() != "query"
                || feature["implementation"]?.GetValue<string>() != "generated"
                || !steps.SequenceEqual(["authorize", "query"])
                || (feature["input"] as JsonArray)?.Count > 0
                || output.Count != 1
                || output[0]["typeRef"]?.GetValue<string>() != entity["name"]?.GetValue<string>()
                || output[0]["collection"]?.GetValue<bool>() != true
                || api["method"]?.GetValue<string>() != "GET")
            {
                skipped.Add(new JsonObject { ["featureId"] = fid, ["reason"] = "UNSUPPORTED_FEATURE" });
                continue;
            }

            var route = api["path"]?.GetValue<string>() ?? "";
            var op = api["operationId"]?.GetValue<string>() ?? "";
            if (!QueryRouteRegex().IsMatch(route) || !OpIdRegex().IsMatch(op))
            {
                skipped.Add(new JsonObject { ["featureId"] = fid, ["reason"] = "UNSUPPORTED_ROUTE" });
                continue;
            }

            var wsRoles = new HashSet<string>(StringComparer.Ordinal);
            var ownerRoles = new HashSet<(string Role, string Field)>();
            var fields = (entity["fields"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            foreach (var matrix in (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>())
            {
                foreach (var grant in (matrix["grants"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (grant["featureId"]?.GetValue<string>() != fid || grant["action"]?.GetValue<string>() != "List") continue;
                    var scopeKind = grant["scopeKind"]?.GetValue<string>();
                    if (scopeKind == "workspace") wsRoles.Add(matrix["roleId"]!.GetValue<string>());
                    else if (scopeKind == "owner")
                    {
                        var scopeFieldId = grant["scopeFieldId"]?.GetValue<string>();
                        var field = fields.FirstOrDefault(f => f["stableId"]?.GetValue<string>() == scopeFieldId && f["type"]?.GetValue<string>() == "uuid");
                        if (field is not null)
                            ownerRoles.Add((matrix["roleId"]!.GetValue<string>(), RuntimeTypes.Identifier(field["name"]!.GetValue<string>())));
                    }
                }
            }

            if (wsRoles.Count == 0 && ownerRoles.Count == 0)
            {
                skipped.Add(new JsonObject { ["featureId"] = fid, ["reason"] = "NO_SUPPORTED_GRANT" });
                continue;
            }
            if (!routes.Add(route) || !operations.Add(op))
                throw new InvalidOperationException("Duplicate generated route or operation ID");

            queries.Add(new JsonObject
            {
                ["featureId"] = fid,
                ["name"] = feature["name"]!.GetValue<string>(),
                ["entity"] = RuntimeTypes.Identifier(entity["name"]!.GetValue<string>()),
                ["primaryKey"] = RuntimeTypes.Identifier(entity["primaryKey"]!.GetValue<string>()),
                ["path"] = route,
                ["operationId"] = op,
                ["workspaceRoles"] = new JsonArray(wsRoles.OrderBy(r => r, StringComparer.Ordinal).Select(r => JsonValue.Create(r)).ToArray()),
                ["ownerRoles"] = new JsonArray(ownerRoles.OrderBy(x => x).Select(x => new JsonObject { ["role"] = x.Role, ["field"] = x.Field }).ToArray()),
                ["fields"] = new JsonArray(fields.Select(f => JsonValue.Create(RuntimeTypes.Identifier(f["name"]!.GetValue<string>()))).ToArray())
            });
        }
        return new QueryCompilationResult(queries, skipped);
    }

    public static QueryCompilationResult CompileDetails(JsonObject ir, IReadOnlyList<JsonObject> queries)
    {
        var entities = (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(e => e["name"]!.GetValue<string>(), StringComparer.Ordinal);
        var details = new List<JsonObject>();
        var skipped = new List<JsonObject>();
        var operations = queries.Select(q => q["operationId"]!.GetValue<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var routes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var feature in (ir["features"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(f => f["id"]!.GetValue<string>(), StringComparer.Ordinal))
        {
            var fid = feature["id"]!.GetValue<string>();
            var output = (feature["output"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            var inputs = (feature["input"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            var api = feature["api"]?.AsObject() ?? new JsonObject();
            var entityId = feature["entityId"]?.GetValue<string>() ?? "";
            var steps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>()).ToArray() ?? [];

            if (!entities.TryGetValue(entityId, out var entity)
                || feature["kind"]?.GetValue<string>() != "query"
                || feature["implementation"]?.GetValue<string>() != "generated"
                || !steps.SequenceEqual(["authorize", "query"])
                || api["method"]?.GetValue<string>() != "GET"
                || output.Count != 1
                || output[0]["collection"]?.GetValue<bool>() == true
                || output[0]["typeRef"]?.GetValue<string>() != entity["name"]?.GetValue<string>()
                || inputs.Count != 1)
                continue;

            var parameter = inputs[0];
            var fields = (entity["fields"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            var key = fields.FirstOrDefault(f => f["name"]?.GetValue<string>() == entity["primaryKey"]?.GetValue<string>());
            var paramName = parameter["name"]?.GetValue<string>() ?? "";
            var route = api["path"]?.GetValue<string>() ?? "";
            var op = api["operationId"]?.GetValue<string>() ?? "";
            var match = DetailRouteRegex().Match(route);

            if (key is null || key["type"]?.GetValue<string>() != "uuid" || key["required"]?.GetValue<bool>() != true
                || parameter["typeRef"]?.GetValue<string>() != "uuid" || parameter["required"]?.GetValue<bool>() != true
                || parameter["collection"]?.GetValue<bool>() == true
                || !match.Success || match.Groups[2].Value != paramName || !OpIdRegex().IsMatch(op))
            {
                skipped.Add(new JsonObject { ["featureId"] = fid, ["reason"] = "UNSUPPORTED_DETAIL_CONTRACT" });
                continue;
            }

            var wsRoles = new HashSet<string>(StringComparer.Ordinal);
            var ownerRoles = new HashSet<(string Role, string Field)>();
            foreach (var matrix in (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>())
            {
                foreach (var grant in (matrix["grants"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (grant["featureId"]?.GetValue<string>() != fid || grant["action"]?.GetValue<string>() != "Read") continue;
                    var scopeKind = grant["scopeKind"]?.GetValue<string>();
                    if (scopeKind == "workspace") wsRoles.Add(matrix["roleId"]!.GetValue<string>());
                    else if (scopeKind == "owner")
                    {
                        var scopeFieldId = grant["scopeFieldId"]?.GetValue<string>();
                        var field = fields.FirstOrDefault(f => f["stableId"]?.GetValue<string>() == scopeFieldId && f["type"]?.GetValue<string>() == "uuid");
                        if (field is not null)
                            ownerRoles.Add((matrix["roleId"]!.GetValue<string>(), RuntimeTypes.Identifier(field["name"]!.GetValue<string>())));
                    }
                }
            }

            if (wsRoles.Count == 0 && ownerRoles.Count == 0)
            {
                skipped.Add(new JsonObject { ["featureId"] = fid, ["reason"] = "NO_SUPPORTED_READ_GRANT" });
                continue;
            }

            var routeBase = match.Groups[1].Value;
            if (!routes.Add(routeBase) || !operations.Add(op))
                throw new InvalidOperationException("Duplicate generated detail route or operation ID");

            details.Add(new JsonObject
            {
                ["featureId"] = fid,
                ["name"] = feature["name"]!.GetValue<string>(),
                ["entity"] = RuntimeTypes.Identifier(entity["name"]!.GetValue<string>()),
                ["primaryKey"] = RuntimeTypes.Identifier(key["name"]!.GetValue<string>()),
                ["path"] = route,
                ["routeParameter"] = paramName,
                ["routePattern"] = routeBase + "/{" + paramName + ":guid}",
                ["operationId"] = op,
                ["workspaceRoles"] = new JsonArray(wsRoles.OrderBy(r => r, StringComparer.Ordinal).Select(r => JsonValue.Create(r)).ToArray()),
                ["ownerRoles"] = new JsonArray(ownerRoles.OrderBy(x => x).Select(x => new JsonObject { ["role"] = x.Role, ["field"] = x.Field }).ToArray()),
                ["fields"] = new JsonArray(fields.Select(f => JsonValue.Create(RuntimeTypes.Identifier(f["name"]!.GetValue<string>()))).ToArray())
            });
        }
        return new QueryCompilationResult(details, skipped);
    }

    private static string RolePredicate(JsonObject item)
    {
        var roles = (item["workspaceRoles"] as JsonArray ?? []).Select(r => $"user.IsInRole({RuntimeTypes.Literal(r!.GetValue<string>())})").ToList();
        return roles.Count > 0 ? string.Join(" || ", roles) : "false";
    }

    private static List<string> EmitResourceCapabilities(IReadOnlyList<JsonObject> queries)
    {
        if (queries.Count == 0) return [];
        var revision = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(queries))));
        var lines = new List<string>
        {
            $"        app.MapGet({RuntimeTypes.Literal(RuntimeApiContracts.ResourceCapabilitiesPath)}, (ClaimsPrincipal user, HttpContext http) =>",
            "        {",
            "            http.Response.Headers.CacheControl = \"private, no-store\";",
            "            if (!Guid.TryParse(user.FindFirst(\"workspace_id\")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId) return Results.Forbid();",
            "            var entries = new List<object>();"
        };
        if (queries.Any(q => (q["ownerRoles"] as JsonArray)?.Count > 0))
            lines.Add("            var validActor = Guid.TryParse(user.FindFirst(\"sub\")?.Value, out var actorId) && actorId != Guid.Empty;");
        foreach (var q in queries)
        {
            var ws = RolePredicate(q);
            var ownerRoleNames = (q["ownerRoles"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(o => o["role"]!.GetValue<string>()).Distinct(StringComparer.Ordinal).OrderBy(r => r, StringComparer.Ordinal).ToList();
            var owner = string.Join(" || ", ownerRoleNames.Select(r => $"user.IsInRole({RuntimeTypes.Literal(r)})"));
            var cond = owner.Length > 0 ? $"({ws}) || (validActor && ({owner}))" : ws;
            lines.Add($"            if ({cond}) entries.Add(new {{ featureId = {RuntimeTypes.Literal(q["featureId"]!.GetValue<string>())}, action = \"List\", allowed = true }});");
        }
        lines.Add($"            return Results.Ok(new {{ workspaceId, revision = {RuntimeTypes.Literal(revision)}, entries }});");
        lines.Add($"        }}).WithName({RuntimeTypes.Literal(RuntimeApiContracts.ResourceCapabilitiesOperation)}).RequireAuthorization();");
        return lines;
    }

    public static string EmitQueryEndpoints(
        JsonObject ir,
        IReadOnlyList<JsonObject> queries,
        IReadOnlyList<JsonObject> details,
        IReadOnlyList<JsonObject> creates,
        IReadOnlyList<JsonObject> updates,
        IReadOnlyList<JsonObject> deletes,
        bool normalizedProjections = false,
        bool crmLeadCrud = false)
    {
        var all = queries.Concat(details).Concat(creates).Concat(updates).Concat(deletes);
        if (queries.Count > 0 && all.Any(i =>
            i["path"]!.GetValue<string>().TrimEnd('/').Equals(RuntimeApiContracts.ResourceCapabilitiesPath, StringComparison.OrdinalIgnoreCase)
            || i["operationId"]!.GetValue<string>().Equals(RuntimeApiContracts.ResourceCapabilitiesOperation, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Business scope uses the reserved resource capabilities route or operation ID");

        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var lines = new List<string>
        {
            "// <auto-generated> BusinessForge </auto-generated>",
            "using System.Security.Claims;", "using Microsoft.EntityFrameworkCore;",
            "using BusinessForge.Generated.Models;", "using BusinessForge.Generated.Persistence;",
            "namespace App.Web;", "internal static class BusinessQueryEndpoints", "{",
            "    internal static void MapBusinessQueries(this WebApplication app, Guid workspaceId)", "    {"
        };
        if (normalizedProjections) lines.Insert(1, "using App.Application.Projections;");
        if (crmLeadCrud) { lines.Insert(1, "using App.Web.Generated;"); lines.Add("        app.MapCrmLeadMutations(workspaceId);"); }
        lines.AddRange(EmitResourceCapabilities(queries));

        foreach (var q in queries)
        {
            var entity = prefix + q["entity"]!.GetValue<string>();
            var roles = RolePredicate(q);
            lines.AddRange([
                $"        app.MapGet({RuntimeTypes.Literal(q["path"]!.GetValue<string>())}, async Task<IResult> (ClaimsPrincipal user, {prefix}DbContext db, int? page, int? pageSize, CancellationToken ct) =>",
                "        {",
                "            if (!Guid.TryParse(user.FindFirst(\"workspace_id\")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId) return Results.Forbid();",
                "            var pageNumber = page ?? 1;",
                "            var size = pageSize ?? 25;",
                "            if (pageNumber < 1 || pageNumber > 1000000 || size < 1 || size > 100) return Results.BadRequest(new { error = \"Invalid pagination\" });",
                $"            var query = db.Set<{entity}>().AsNoTracking();",
                $"            if (!({roles}))", "            {"
            ]);
            EmitOwnerGuard(lines, (q["ownerRoles"] as JsonArray ?? []).OfType<JsonObject>().ToList());
            var create = creates.FirstOrDefault(c => c["path"]!.GetValue<string>() == q["path"]!.GetValue<string>());
            var cap = create is not null
                ? ", canCreate = " + string.Join(" || ", (create["workspaceRoles"] as JsonArray ?? []).Select(r => $"user.IsInRole({RuntimeTypes.Literal(r!.GetValue<string>())})"))
                : "";
            if (crmLeadCrud && q["featureId"]?.GetValue<string>() == "CRM.LEADS.LIST")
                cap = ", canCreate = CrmLeadCrudEndpoints.CanCreate(user)";
            lines.AddRange(["            }", "            var total = await query.LongCountAsync(ct);"]);
            var slice = $"query.OrderBy(e => e.{q["primaryKey"]!.GetValue<string>()}).Skip((pageNumber - 1) * size).Take(size)";
            if (normalizedProjections)
                lines.Add($"            var items = await {entity}ReadProjection.Project({slice}).ToListAsync(ct);");
            else
                lines.Add($"            var items = await {slice}\n                .Select(e => new {{ {string.Join(", ", (q["fields"] as JsonArray ?? []).Select(f => "e." + f!.GetValue<string>()))} }}).ToListAsync(ct);");
            lines.Add($"            return Results.Ok(new {{ items, total, page = pageNumber, pageSize = size{cap} }});");
            lines.Add($"        }}).WithName({RuntimeTypes.Literal(q["operationId"]!.GetValue<string>())}).RequireAuthorization();");
        }

        foreach (var d in details)
        {
            var entity = prefix + d["entity"]!.GetValue<string>();
            var update = updates.FirstOrDefault(u => u["readFeatureId"]?.GetValue<string>() == d["featureId"]?.GetValue<string>());
            var http = update is not null ? "HttpContext http, " : "";
            var roles = RolePredicate(d);
            lines.AddRange([
                $"        app.MapGet({RuntimeTypes.Literal(d["routePattern"]!.GetValue<string>())}, async Task<IResult> (ClaimsPrincipal user, {http}{prefix}DbContext db, [Microsoft.AspNetCore.Mvc.FromRoute(Name = {RuntimeTypes.Literal(d["routeParameter"]!.GetValue<string>())})] Guid businessKey, CancellationToken ct) =>",
                "        {",
                "            if (!Guid.TryParse(user.FindFirst(\"workspace_id\")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId) return Results.Forbid();",
                $"            var query = db.Set<{entity}>().AsNoTracking();",
                $"            if (!({roles}))", "            {"
            ]);
            EmitOwnerGuard(lines, (d["ownerRoles"] as JsonArray ?? []).OfType<JsonObject>().ToList());
            lines.Add("            }");
            if (normalizedProjections)
                lines.Add($"            var item = await {entity}ReadProjection.Project(query.Where(e => e.{d["primaryKey"]!.GetValue<string>()} == businessKey)).SingleOrDefaultAsync(ct);");
            else
                lines.Add($"            var item = await query.Where(e => e.{d["primaryKey"]!.GetValue<string>()} == businessKey)\n                .Select(e => new {{ {string.Join(", ", (d["fields"] as JsonArray ?? []).Select(f => "e." + f!.GetValue<string>()))} }}).SingleOrDefaultAsync(ct);");
            lines.Add("            if (item is null) return Results.NotFound();");
            if (update is not null)
            {
                lines.Add($"            http.Response.Headers.ETag = RecordTag({ValidatedUpdateDeleteEmitter.TagValues(update, "item")});");
                var uRoles = string.Join(" || ", (update["workspaceRoles"] as JsonArray ?? []).Select(r => $"user.IsInRole({RuntimeTypes.Literal(r!.GetValue<string>())})"));
                lines.Add($"            http.Response.Headers[\"X-BusinessForge-Can-Update\"] = ({uRoles}) ? \"true\" : \"false\";");
            }
            lines.Add("            return Results.Ok(item);");
            lines.Add($"        }}).WithName({RuntimeTypes.Literal(d["operationId"]!.GetValue<string>())}).RequireAuthorization();");
        }

        if (creates.Count > 0)
        {
            lines.InsertRange(1, ["using System.Text.Json;", "using System.Text.Json.Serialization;", "using App.Application.Validation;"]);
            lines.AddRange(ValidatedCreateEmitter.EmitCreateLines(ir, creates));
            if (updates.Count > 0) lines.AddRange(ValidatedUpdateDeleteEmitter.EmitUpdateLines(ir, updates));
            if (deletes.Count > 0) lines.AddRange(ValidatedUpdateDeleteEmitter.EmitDeleteLines(ir, deletes));
            lines.Add("    }");
            if (updates.Count > 0)
            {
                lines.Add("    private static string RecordTag(params object?[] values) =>");
                lines.Add("        \"\\\"\" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values))) + \"\\\"\";");
                lines.Insert(1, "#nullable enable");
            }
            lines.Add("}");
            lines.AddRange(ValidatedCreateEmitter.EmitCreateRequests(creates));
            return string.Join("\n", lines) + "\n";
        }
        lines.AddRange(["    }", "}"]);
        return string.Join("\n", lines) + "\n";
    }

    private static void EmitOwnerGuard(List<string> lines, IReadOnlyList<JsonObject> owners)
    {
        if (owners.Count == 0) { lines.Add("                return Results.Forbid();"); return; }
        lines.Add("                if (!Guid.TryParse(user.FindFirst(\"sub\")?.Value, out var actorId) || actorId == Guid.Empty) return Results.Forbid();");
        for (var i = 0; i < owners.Count; i++)
            lines.Add($"                var ownerRole{i} = user.IsInRole({RuntimeTypes.Literal(owners[i]["role"]!.GetValue<string>())});");
        lines.Add($"                if (!({string.Join(" || ", Enumerable.Range(0, owners.Count).Select(i => $"ownerRole{i}"))})) return Results.Forbid();");
        lines.Add($"                query = query.Where(e => {string.Join(" || ", Enumerable.Range(0, owners.Count).Select(i => $"(ownerRole{i} && e.{owners[i]["field"]!.GetValue<string>()} == actorId)"))});");
    }
}
