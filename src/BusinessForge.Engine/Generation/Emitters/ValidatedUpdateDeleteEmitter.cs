using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Compiles and emits opt-in optimistic PUT updates and DELETE endpoints.
/// Replaces scripts/validated_update.py and scripts/validated_deletion.py.
/// </summary>
public static partial class ValidatedUpdateDeleteEmitter
{
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_.-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex OpIdRegex();

    public static List<JsonObject> CompileUpdates(
        JsonObject ir,
        IReadOnlyList<JsonObject> queries,
        IReadOnlyList<JsonObject> details,
        IReadOnlyList<JsonObject> creates)
    {
        var readByPath = details.ToDictionary(d => (d["entity"]!.GetValue<string>(), d["path"]!.GetValue<string>()));
        var createByEntity = creates.ToDictionary(c => c["entity"]!.GetValue<string>(), StringComparer.Ordinal);
        var operations = queries.Concat(details).Concat(creates).Select(i => i["operationId"]!.GetValue<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<JsonObject>();

        foreach (var feature in (ir["features"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(f => f["id"]!.GetValue<string>(), StringComparer.Ordinal))
        {
            var steps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>()).ToArray() ?? [];
            if (!steps.SequenceEqual(["authorize", "validate", "update"])) continue;

            var fid = feature["id"]!.GetValue<string>();
            void Fail(string msg) => throw new InvalidOperationException($"{fid}: {msg}");

            var api = feature["api"]?.AsObject() ?? new JsonObject();
            var path = api["path"]?.GetValue<string>() ?? "";
            var op = api["operationId"]?.GetValue<string>() ?? "";
            var name = feature["entityId"]?.GetValue<string>() ?? "";
            var outputs = (feature["output"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];

            if (!readByPath.TryGetValue((name, path), out var read)
                || !createByEntity.TryGetValue(name, out var create)
                || feature["kind"]?.GetValue<string>() != "crud"
                || feature["implementation"]?.GetValue<string>() != "generated"
                || feature["scope"]?.GetValue<string>() != "workspace"
                || feature["sideEffect"]?.GetValue<string>() != "write"
                || api["method"]?.GetValue<string>() != "PUT"
                || outputs.Count != 1
                || outputs[0]["typeRef"]?.GetValue<string>() != name
                || outputs[0]["collection"]?.GetValue<bool>() == true
                || outputs[0]["required"]?.GetValue<bool>() != true)
            {
                Fail("update requires explicit workspace write, a validated Create slice and matching detail GET");
            }

            var fields = create!["fields"]!.AsArray().OfType<JsonObject>().ToList();
            var routeParam = read!["routeParameter"]!.GetValue<string>();
            var expected = new Dictionary<string, (string TypeRef, bool Req)>(StringComparer.Ordinal) { [routeParam] = ("uuid", true) };
            foreach (var f in fields) expected[f["wireName"]!.GetValue<string>()] = ("string", f["required"]!.GetValue<bool>());

            var inputs = (feature["input"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            if (inputs.Count != expected.Count || inputs.Any(i => i["collection"]?.GetValue<bool>() == true)
                || inputs.Any(i => !expected.TryGetValue(i["name"]!.GetValue<string>(), out var exp)
                    || exp != (i["typeRef"]!.GetValue<string>(), i["required"]!.GetValue<bool>())))
                Fail("update parameters do not match the route key and writable fields");

            var roles = (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>()
                .SelectMany(m => (m["grants"] as JsonArray ?? []).OfType<JsonObject>()
                    .Where(g => g["featureId"]?.GetValue<string>() == fid && g["action"]?.GetValue<string>() == "Update" && g["scopeKind"]?.GetValue<string>() == "workspace")
                    .Select(_ => m["roleId"]!.GetValue<string>()))
                .Distinct(StringComparer.Ordinal).OrderBy(r => r, StringComparer.Ordinal).ToList();
            var readRoles = (read["workspaceRoles"] as JsonArray ?? []).Select(r => r!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            if (roles.Count == 0 || roles.Any(r => !readRoles.Contains(r)))
                Fail("update requires explicit workspace Update and companion Read grants");

            if (!OpIdRegex().IsMatch(op) || !operations.Add(op) || !seen.Add(path))
                Fail("duplicate or invalid update route or operation ID");

            result.Add(new JsonObject
            {
                ["featureId"] = fid,
                ["name"] = feature["name"]!.GetValue<string>(),
                ["entity"] = RuntimeTypes.Identifier(name),
                ["path"] = path,
                ["routePattern"] = read["routePattern"]!.GetValue<string>(),
                ["routeParameter"] = routeParam,
                ["operationId"] = op,
                ["primaryKey"] = read["primaryKey"]!.GetValue<string>(),
                ["fields"] = create["fields"]!.DeepClone(),
                ["workspaceRoles"] = new JsonArray(roles.Select(r => JsonValue.Create(r)).ToArray()),
                ["readFeatureId"] = read["featureId"]!.GetValue<string>(),
                ["uniqueRules"] = create["uniqueRules"]!.DeepClone()
            });
        }
        return result;
    }

    public static List<JsonObject> CompileDeletes(
        JsonObject ir,
        IReadOnlyList<JsonObject> queries,
        IReadOnlyList<JsonObject> details,
        IReadOnlyList<JsonObject> creates,
        IReadOnlyList<JsonObject> updates)
    {
        var byPath = updates.ToDictionary(u => (u["entity"]!.GetValue<string>(), u["path"]!.GetValue<string>()));
        var operations = queries.Concat(details).Concat(creates).Concat(updates).Select(i => i["operationId"]!.GetValue<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<JsonObject>();

        foreach (var feature in (ir["features"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(f => f["id"]!.GetValue<string>(), StringComparer.Ordinal))
        {
            var steps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>()).ToArray() ?? [];
            if (!steps.SequenceEqual(["authorize", "delete"])) continue;

            var fid = feature["id"]!.GetValue<string>();
            void Fail(string msg) => throw new InvalidOperationException($"{fid}: {msg}");

            var api = feature["api"]?.AsObject() ?? new JsonObject();
            var path = api["path"]?.GetValue<string>() ?? "";
            var op = api["operationId"]?.GetValue<string>() ?? "";
            var entity = feature["entityId"]?.GetValue<string>() ?? "";
            if (!byPath.TryGetValue((entity, path), out var update)
                || feature["kind"]?.GetValue<string>() != "crud"
                || feature["implementation"]?.GetValue<string>() != "generated"
                || feature["sideEffect"]?.GetValue<string>() != "write"
                || feature["scope"]?.GetValue<string>() != "workspace"
                || api["method"]?.GetValue<string>() != "DELETE"
                || (feature["output"] as JsonArray)?.Count > 0)
                Fail("delete requires an explicit workspace write, matching versioned GET/PUT, and no response body");

            var inputs = (feature["input"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            if (inputs.Count != 1 || inputs[0]["name"]?.GetValue<string>() != update!["routeParameter"]!.GetValue<string>()
                || inputs[0]["typeRef"]?.GetValue<string>() != "uuid" || inputs[0]["required"]?.GetValue<bool>() != true
                || inputs[0]["collection"]?.GetValue<bool>() == true)
                Fail("delete requires one typed UUID route parameter");

            if ((ir["relationships"] as JsonArray ?? []).OfType<JsonObject>().Any(r => r["from"]?.GetValue<string>() == entity || r["to"]?.GetValue<string>() == entity))
                Fail("delete requires reviewed relationship behavior; cascading deletes are not generated");

            var roles = (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>()
                .SelectMany(m => (m["grants"] as JsonArray ?? []).OfType<JsonObject>()
                    .Where(g => g["featureId"]?.GetValue<string>() == fid && g["action"]?.GetValue<string>() == "Delete" && g["scopeKind"]?.GetValue<string>() == "workspace")
                    .Select(_ => m["roleId"]!.GetValue<string>()))
                .Distinct(StringComparer.Ordinal).OrderBy(r => r, StringComparer.Ordinal).ToList();
            var companion = details.First(d => d["featureId"]!.GetValue<string>() == update["readFeatureId"]!.GetValue<string>());
            var compRoles = (companion["workspaceRoles"] as JsonArray ?? []).Select(r => r!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            if (roles.Count == 0 || roles.Any(r => !compRoles.Contains(r)))
                Fail("delete requires explicit workspace Delete and companion Read grants");
            if (!OpIdRegex().IsMatch(op) || !operations.Add(op) || !usedPaths.Add(path))
                Fail("duplicate or invalid delete route or operation ID");

            var cloned = update.DeepClone().AsObject();
            cloned["featureId"] = fid;
            cloned["name"] = feature["name"]!.GetValue<string>();
            cloned["workspaceRoles"] = new JsonArray(roles.Select(r => JsonValue.Create(r)).ToArray());
            cloned["operationId"] = op;
            result.Add(cloned);
        }
        return result;
    }

    public static string TagValues(JsonObject update, string variable) =>
        string.Join(", ", new[] { $"{variable}.{update["primaryKey"]!.GetValue<string>()}" }
            .Concat((update["fields"] as JsonArray ?? []).OfType<JsonObject>().Select(f => $"{variable}.{f["name"]!.GetValue<string>()}")));

    public static List<string> EmitUpdateLines(JsonObject ir, IReadOnlyList<JsonObject> updates)
    {
        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var lines = new List<string>();
        foreach (var u in updates)
        {
            var name = u["entity"]!.GetValue<string>();
            var entity = prefix + name;
            var pk = u["primaryKey"]!.GetValue<string>();
            var roles = string.Join(" || ", (u["workspaceRoles"] as JsonArray ?? []).Select(r => $"user.IsInRole({RuntimeTypes.Literal(r!.GetValue<string>())})"));
            var fields = (u["fields"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            lines.AddRange([
                $"        app.MapPut({RuntimeTypes.Literal(u["routePattern"]!.GetValue<string>())}, async Task<IResult> (ClaimsPrincipal user, HttpContext http,",
                $"            [Microsoft.AspNetCore.Mvc.FromRoute(Name = {RuntimeTypes.Literal(u["routeParameter"]!.GetValue<string>())})] Guid businessKey,",
                $"            Create{name}Request input, {prefix}DbContext db, CancellationToken ct) =>",
                "        {",
                "            if (!Guid.TryParse(user.FindFirst(\"workspace_id\")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId ||",
                $"                !({roles})) return Results.Forbid();",
                "            var supplied = http.Request.Headers.IfMatch;",
                "            if (supplied.Count == 0) return Results.StatusCode(428);",
                $"            var current = await db.Set<{entity}>().AsNoTracking().SingleOrDefaultAsync(r => r.{pk} == businessKey, ct);",
                "            if (current is null) return Results.NotFound();",
                $"            if (supplied.Count != 1 || !string.Equals(supplied[0], RecordTag({TagValues(u, "current")}), StringComparison.Ordinal))",
                "                return Results.StatusCode(412);",
                $"            var updated = new {entity}",
                "            {",
                $"                {pk} = businessKey,"
            ]);
            foreach (var f in fields)
            {
                var prop = f["name"]!.GetValue<string>();
                lines.Add($"                {prop} = input.{prop}?.Trim(){(f["required"]!.GetValue<bool>() ? " ?? \"\"" : "")},");
            }
            var unchanged = string.Join(" && ", fields.Select(f => $"r.{f["name"]!.GetValue<string>()} == current.{f["name"]!.GetValue<string>()}"));
            lines.AddRange(["            };", $"            var failures = BusinessValidation.Validate{name}(updated);"]);
            lines.AddRange(ValidatedCreateEmitter.EmitValidationProblem());
            lines.Add("            int written;");
            var writes = new List<string> { $"written = await db.Set<{entity}>().Where(r => r.{pk} == businessKey && {unchanged})", "    .ExecuteUpdateAsync(setters => setters" };
            foreach (var f in fields) writes.Add($"        .SetProperty(r => r.{f["name"]!.GetValue<string>()}, updated.{f["name"]!.GetValue<string>()})");
            writes.Add("        , ct);");
            lines.AddRange(ValidatedCreateEmitter.EmitConstraintGuard(u, writes));
            lines.AddRange([
                "            if (written != 1) return Results.StatusCode(412);",
                $"            http.Response.Headers.ETag = RecordTag({TagValues(u, "updated")});",
                "            return Results.Ok(updated);",
                $"        }}).WithName({RuntimeTypes.Literal(u["operationId"]!.GetValue<string>())}).RequireAuthorization();"
            ]);
        }
        return lines;
    }

    public static List<string> EmitDeleteLines(JsonObject ir, IReadOnlyList<JsonObject> deletes)
    {
        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var lines = new List<string>();
        foreach (var d in deletes)
        {
            var entity = prefix + d["entity"]!.GetValue<string>();
            var pk = d["primaryKey"]!.GetValue<string>();
            var roles = string.Join(" || ", (d["workspaceRoles"] as JsonArray ?? []).Select(r => $"user.IsInRole({RuntimeTypes.Literal(r!.GetValue<string>())})"));
            var unchanged = string.Join(" && ", (d["fields"] as JsonArray ?? []).OfType<JsonObject>().Select(f => $"r.{f["name"]!.GetValue<string>()} == current.{f["name"]!.GetValue<string>()}"));
            lines.AddRange([
                $"        app.MapDelete({RuntimeTypes.Literal(d["routePattern"]!.GetValue<string>())}, async Task<IResult> (ClaimsPrincipal user, HttpContext http,",
                $"            [Microsoft.AspNetCore.Mvc.FromRoute(Name = {RuntimeTypes.Literal(d["routeParameter"]!.GetValue<string>())})] Guid businessKey,",
                $"            {prefix}DbContext db, CancellationToken ct) =>",
                "        {",
                "            if (!Guid.TryParse(user.FindFirst(\"workspace_id\")?.Value, out var actorWorkspace) ||",
                $"                actorWorkspace != workspaceId || !({roles})) return Results.Forbid();",
                "            var supplied = http.Request.Headers.IfMatch;",
                "            if (supplied.Count == 0) return Results.StatusCode(428);",
                $"            var current = await db.Set<{entity}>().AsNoTracking().SingleOrDefaultAsync(r => r.{pk} == businessKey, ct);",
                "            if (current is null) return Results.NotFound();",
                $"            if (supplied.Count != 1 || !string.Equals(supplied[0], RecordTag({TagValues(d, "current")}), StringComparison.Ordinal))",
                "                return Results.StatusCode(412);",
                $"            var count = await db.Set<{entity}>().Where(r => r.{pk} == businessKey && {unchanged}).ExecuteDeleteAsync(ct);",
                "            return count == 1 ? Results.NoContent() : Results.StatusCode(412);",
                $"        }}).WithName({RuntimeTypes.Literal(d["operationId"]!.GetValue<string>())}).RequireAuthorization();"
            ]);
        }
        return lines;
    }

    public static JsonObject AddUpdateOpenApi(JsonObject spec, JsonObject ir, IReadOnlyList<JsonObject> updates)
    {
        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var paths = spec["paths"]!.AsObject();
        foreach (var u in updates)
        {
            var pathObj = paths[u["path"]!.GetValue<string>()]!.AsObject();
            var tag = new JsonObject { ["schema"] = new JsonObject { ["type"] = "string" } };
            pathObj["get"]!["responses"]!["200"]!["headers"] = new JsonObject
            {
                ["ETag"] = tag.DeepClone(),
                ["X-BusinessForge-Can-Update"] = new JsonObject { ["schema"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("true", "false") } }
            };
            pathObj["put"] = new JsonObject
            {
                ["operationId"] = u["operationId"]!.GetValue<string>(),
                ["summary"] = u["name"]!.GetValue<string>(),
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["parameters"] = new JsonArray(
                    new JsonObject { ["name"] = u["routeParameter"]!.GetValue<string>(), ["in"] = "path", ["required"] = true, ["schema"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" } },
                    new JsonObject { ["name"] = "If-Match", ["in"] = "header", ["required"] = true, ["schema"] = new JsonObject { ["type"] = "string" } }),
                ["requestBody"] = new JsonObject
                {
                    ["required"] = true,
                    ["content"] = new JsonObject { ["application/json"] = new JsonObject { ["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/Create{u["entity"]!.GetValue<string>()}Request" } } }
                },
                ["responses"] = new JsonObject
                {
                    ["200"] = new JsonObject
                    {
                        ["description"] = "Updated",
                        ["headers"] = new JsonObject { ["ETag"] = tag.DeepClone() },
                        ["content"] = new JsonObject { ["application/json"] = new JsonObject { ["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/{prefix}{u["entity"]!.GetValue<string>()}" } } }
                    },
                    ["400"] = new JsonObject { ["description"] = "Invalid record" },
                    ["401"] = new JsonObject { ["description"] = "Authentication required" },
                    ["403"] = new JsonObject { ["description"] = "Permission denied" },
                    ["404"] = new JsonObject { ["description"] = "Record not found" },
                    ["412"] = new JsonObject { ["description"] = "Stale entity version" },
                    ["428"] = new JsonObject { ["description"] = "If-Match is required" }
                }
            };
        }
        return spec;
    }

    public static JsonObject AddDeleteOpenApi(JsonObject spec, IReadOnlyList<JsonObject> deletes)
    {
        var paths = spec["paths"]!.AsObject();
        foreach (var d in deletes)
        {
            paths[d["path"]!.GetValue<string>()]!["delete"] = new JsonObject
            {
                ["operationId"] = d["operationId"]!.GetValue<string>(),
                ["summary"] = d["name"]!.GetValue<string>(),
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["parameters"] = new JsonArray(
                    new JsonObject { ["name"] = d["routeParameter"]!.GetValue<string>(), ["in"] = "path", ["required"] = true, ["schema"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" } },
                    new JsonObject { ["name"] = "If-Match", ["in"] = "header", ["required"] = true, ["schema"] = new JsonObject { ["type"] = "string" } }),
                ["responses"] = new JsonObject
                {
                    ["204"] = new JsonObject { ["description"] = "Deleted" },
                    ["401"] = new JsonObject { ["description"] = "Authentication required" },
                    ["403"] = new JsonObject { ["description"] = "Permission denied" },
                    ["404"] = new JsonObject { ["description"] = "Record not found" },
                    ["412"] = new JsonObject { ["description"] = "Stale entity version" },
                    ["428"] = new JsonObject { ["description"] = "If-Match is required" }
                }
            };
        }
        return spec;
    }
}
