using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Compiles and emits opt-in validated Create endpoints and OpenAPI extensions.
/// Replaces scripts/validated_creation.py.
/// </summary>
public static partial class ValidatedCreateEmitter
{
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_.-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex OpIdRegex();

    private static readonly Dictionary<string, (string RequestType, string OpenApiType, string? OpenApiFormat)> SupportedScalarTypes = new(StringComparer.Ordinal)
    {
        ["string"] = ("string?", "string", null),
        ["datetime"] = ("DateTimeOffset?", "string", "date-time"),
        ["date"] = ("DateOnly?", "string", "date"),
        ["time"] = ("TimeOnly?", "string", "time"),
        ["uuid"] = ("Guid?", "string", "uuid"),
        ["bool"] = ("bool?", "boolean", null),
        ["int"] = ("int?", "integer", "int32"),
        ["long"] = ("long?", "integer", "int64"),
        ["decimal"] = ("decimal?", "number", null),
        ["double"] = ("double?", "number", "double"),
        ["float"] = ("float?", "number", "float"),
    };

    private static string ScalarAssignExpr(string prop, string fieldType, bool required) => fieldType switch
    {
        "string" => $"input.{prop}?.Trim()" + (required ? " ?? \"\"" : ""),
        "datetime" => required ? $"input.{prop}?.ToUniversalTime() ?? default" : $"input.{prop}?.ToUniversalTime()",
        _ => required ? $"input.{prop} ?? default" : $"input.{prop}"
    };

    public static List<JsonObject> CompileCreates(
        JsonObject ir,
        IReadOnlyList<JsonObject> queries,
        IReadOnlyList<JsonObject> details)
    {
        var reads = queries.ToDictionary(q => (q["entity"]!.GetValue<string>(), q["path"]!.GetValue<string>()));
        var entities = (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(e => e["name"]!.GetValue<string>(), StringComparer.Ordinal);
        var operations = queries.Concat(details).Select(i => i["operationId"]!.GetValue<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var creates = new List<JsonObject>();
        var seenRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var feature in (ir["features"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(f => f["id"]!.GetValue<string>(), StringComparer.Ordinal))
        {
            var steps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>()).ToArray() ?? [];
            if (!steps.SequenceEqual(["authorize", "validate", "create"])) continue;

            var fid = feature["id"]!.GetValue<string>();
            void Fail(string msg) => throw new InvalidOperationException($"{fid}: {msg}");

            var api = feature["api"]?.AsObject() ?? new JsonObject();
            var path = api["path"]?.GetValue<string>() ?? "";
            var op = api["operationId"]?.GetValue<string>() ?? "";
            var name = feature["entityId"]?.GetValue<string>() ?? "";
            var outputs = (feature["output"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];

            if (!entities.TryGetValue(name, out var entity)
                || feature["implementation"]?.GetValue<string>() != "generated"
                || feature["kind"]?.GetValue<string>() != "crud"
                || feature["sideEffect"]?.GetValue<string>() != "write"
                || feature["scope"]?.GetValue<string>() != "workspace"
                || api["method"]?.GetValue<string>() != "POST"
                || !reads.TryGetValue((name, path), out var readQuery)
                || outputs.Count != 1
                || outputs[0]["typeRef"]?.GetValue<string>() != name
                || outputs[0]["collection"]?.GetValue<bool>() == true
                || outputs[0]["required"]?.GetValue<bool>() != true)
            {
                Fail("unsupported create contract; needs explicit write and companion GET with the same route");
            }

            var fields = (entity!["fields"] as JsonArray ?? []).OfType<JsonObject>()
                .ToDictionary(f => f["name"]!.GetValue<string>(), StringComparer.Ordinal);
            var key = entity["primaryKey"]!.GetValue<string>();
            if (!fields.TryGetValue(key, out var keyField) || keyField["type"]?.GetValue<string>() != "uuid")
                Fail("create requires a server-assigned UUID key");

            var writable = fields.Where(kv => kv.Key != key).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            var inputs = (feature["input"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            var names = inputs.Select(i => RuntimeTypes.Pascal(i["name"]!.GetValue<string>())).ToList();
            if (names.Count != writable.Count || !names.ToHashSet(StringComparer.Ordinal).SetEquals(writable.Keys))
                Fail("create input must match the writable scalar fields exactly");
            if (writable.Values.Any(f => !SupportedScalarTypes.ContainsKey(f["type"]?.GetValue<string>() ?? "")))
                Fail("create pilot only supports scalar fields");
            if (names.Zip(inputs).Any(pair =>
                pair.Second["typeRef"]?.GetValue<string>() != writable[pair.First]["type"]?.GetValue<string>()
                || pair.Second["collection"]?.GetValue<bool>() == true
                || pair.Second["required"]?.GetValue<bool>() != writable[pair.First]["required"]?.GetValue<bool>()))
                Fail("create inputs must match the entity field types and required flags");
            if (!writable.Values.Any(f => f["required"]?.GetValue<bool>() == true))
                Fail("create pilot requires at least one required field");

            var entityStableId = entity["stableId"]?.GetValue<string>();
            var rules = (ir["rules"] as JsonArray ?? []).OfType<JsonObject>()
                .Where(r => r["entityName"]?.GetValue<string>() == name
                    || r["entityId"]?.GetValue<string>() == name
                    || (entityStableId is not null && r["entityId"]?.GetValue<string>() == entityStableId))
                .ToList();

            var reqRules = rules.Where(r => r["kind"]?.GetValue<string>() == "required" && r["fieldType"]?.GetValue<string>() == "string" && r["featureId"] is null).ToList();
            var uniqRules = rules.Where(r => r["kind"]?.GetValue<string>() == "unique" && r["validatorTarget"]?.GetValue<string>() == "databaseUnique" && r["fieldType"]?.GetValue<string>() == "string" && r["featureId"] is null).ToList();
            var emailRules = rules.Where(r => r["kind"]?.GetValue<string>() == "email" && r["validatorTarget"]?.GetValue<string>() == "fluentValidation" && r["fieldType"]?.GetValue<string>() == "string" && writable.ContainsKey(r["fieldName"]?.GetValue<string>() ?? "") && r["featureId"] is null).ToList();

            var reqFields = writable.Where(kv => kv.Value["required"]?.GetValue<bool>() == true && kv.Value["type"]?.GetValue<string>() == "string").Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);
            var uniqFields = writable.Where(kv => kv.Value["unique"]?.GetValue<bool>() == true).Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);

            if (reqRules.Count != reqFields.Count
                || !reqRules.Select(r => r["fieldName"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal).SetEquals(reqFields)
                || uniqRules.Count != uniqFields.Count
                || !uniqRules.Select(r => r["fieldName"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal).SetEquals(uniqFields)
                || rules.Any(r => !reqRules.Contains(r) && !uniqRules.Contains(r) && !emailRules.Contains(r)
                    && !(r["kind"]?.GetValue<string>() == "required" && r["featureId"] is null && (r["fieldName"]?.GetValue<string>() == key || writable.ContainsKey(r["fieldName"]?.GetValue<string>() ?? ""))))
                || uniqRules.Any(r => string.IsNullOrEmpty(r["constraintName"]?.GetValue<string>()) || System.Text.Encoding.UTF8.GetByteCount(r["constraintName"]!.GetValue<string>()) > 63)
                || uniqRules.Select(r => r["constraintName"]!.GetValue<string>()).Distinct(StringComparer.Ordinal).Count() != uniqRules.Count)
                Fail("create has an unsupported validation rule");

            var roles = (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>()
                .SelectMany(m => (m["grants"] as JsonArray ?? []).OfType<JsonObject>()
                    .Where(g => g["featureId"]?.GetValue<string>() == fid && g["action"]?.GetValue<string>() == "Create" && g["scopeKind"]?.GetValue<string>() == "workspace")
                    .Select(_ => m["roleId"]!.GetValue<string>()))
                .Distinct(StringComparer.Ordinal).OrderBy(r => r, StringComparer.Ordinal).ToList();
            var readRoles = (readQuery["workspaceRoles"] as JsonArray ?? []).Select(r => r!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            if (roles.Count == 0 || roles.Any(r => !readRoles.Contains(r)))
                Fail("create requires explicit workspace Create and companion List grants");
            if (!OpIdRegex().IsMatch(op) || !operations.Add(op) || !seenRoutes.Add(path))
                Fail("duplicate or invalid create route or operation ID");

            creates.Add(new JsonObject
            {
                ["featureId"] = fid,
                ["name"] = feature["name"]!.GetValue<string>(),
                ["entity"] = RuntimeTypes.Identifier(name),
                ["path"] = path,
                ["operationId"] = op,
                ["primaryKey"] = RuntimeTypes.Identifier(key),
                ["workspaceRoles"] = new JsonArray(roles.Select(r => JsonValue.Create(r)).ToArray()),
                ["uniqueRules"] = new JsonArray(uniqRules.OrderBy(r => r["id"]!.GetValue<string>(), StringComparer.Ordinal).Select(r => r.DeepClone()).ToArray()),
                ["fields"] = new JsonArray(names.Select(p => new JsonObject
                {
                    ["name"] = RuntimeTypes.Identifier(p),
                    ["wireName"] = char.ToLowerInvariant(p[0]) + p[1..],
                    ["type"] = writable[p]["type"]!.GetValue<string>(),
                    ["required"] = writable[p]["required"]!.GetValue<bool>()
                }).ToArray())
            });
        }
        return creates;
    }

    public static List<string> EmitCreateLines(JsonObject ir, IReadOnlyList<JsonObject> creates)
    {
        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var lines = new List<string>();
        foreach (var c in creates)
        {
            var name = c["entity"]!.GetValue<string>();
            var entity = prefix + name;
            var roles = string.Join(" || ", (c["workspaceRoles"] as JsonArray ?? []).Select(r => $"user.IsInRole({RuntimeTypes.Literal(r!.GetValue<string>())})"));
            lines.AddRange([
                $"        app.MapPost({RuntimeTypes.Literal(c["path"]!.GetValue<string>())}, async Task<IResult> (ClaimsPrincipal user, Create{name}Request input, {prefix}DbContext db, CancellationToken ct) =>",
                "        {",
                "            if (!Guid.TryParse(user.FindFirst(\"workspace_id\")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId ||",
                $"                !({roles})) return Results.Forbid();",
                "            var preFailures = new List<BusinessValidationFailure>();",
            ]);
            foreach (var f in (c["fields"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var prop = f["name"]!.GetValue<string>();
                var ftype = f["type"]?.GetValue<string>() ?? "string";
                if (ftype != "string" && f["required"]!.GetValue<bool>())
                    lines.Add($"            if (input.{prop} is null) preFailures.Add(new({RuntimeTypes.Literal($"{name}_{prop}_REQUIRED")}, {RuntimeTypes.Literal(prop)}, {RuntimeTypes.Literal($"{name}_{prop}_REQUIRED")}, {RuntimeTypes.Literal($"{prop} is required")}));");
            }
            lines.AddRange([
                $"            var entity = new {entity}",
                "            {",
                $"                {c["primaryKey"]!.GetValue<string>()} = Guid.NewGuid(),"
            ]);
            foreach (var f in (c["fields"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var prop = f["name"]!.GetValue<string>();
                var ftype = f["type"]?.GetValue<string>() ?? "string";
                var val = ScalarAssignExpr(prop, ftype, f["required"]!.GetValue<bool>());
                lines.Add($"                {prop} = {val},");
            }
            lines.AddRange([
                "            };",
                $"            var failures = preFailures.Concat(BusinessValidation.Validate{name}(entity)).ToList();"
            ]);
            lines.AddRange(EmitValidationProblem());
            lines.Add($"            db.Set<{entity}>().Add(entity);");
            lines.AddRange(EmitConstraintGuard(c, ["await db.SaveChangesAsync(ct);"]));
            lines.AddRange([
                "            return Results.Json(entity, statusCode: 201);",
                $"        }}).WithName({RuntimeTypes.Literal(c["operationId"]!.GetValue<string>())}).RequireAuthorization();"
            ]);
        }
        return lines;
    }

    public static string[] EmitValidationProblem() =>
    [
        "            if (failures.Count > 0) return Results.ValidationProblem(failures",
        "                .GroupBy(f => JsonNamingPolicy.CamelCase.ConvertName(f.Field), StringComparer.Ordinal)",
        "                .ToDictionary(group => group.Key, group => group.Select(f => f.Message).ToArray()),",
        "                extensions: new Dictionary<string, object?> { [\"errorCodes\"] = failures",
        "                    .GroupBy(f => JsonNamingPolicy.CamelCase.ConvertName(f.Field), StringComparer.Ordinal)",
        "                    .ToDictionary(group => group.Key, group => group.Select(f => f.Code).ToArray()) });",
    ];

    public static List<string> EmitConstraintGuard(JsonObject endpoint, IReadOnlyList<string> writes)
    {
        var rules = (endpoint["uniqueRules"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        if (rules.Count == 0) return writes.Select(w => "            " + w).ToList();

        var entity = endpoint["entity"]!.GetValue<string>();
        var filters = string.Join(" or ", rules.Select(r => RuntimeTypes.Literal(r["constraintName"]!.GetValue<string>())));
        var lines = new List<string> { "            try", "            {" };
        lines.AddRange(writes.Select(w => "                " + w));
        lines.AddRange([
            "            }",
            "            catch (Exception error) when ((error is DbUpdateException ? error.InnerException : error)",
            "                is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation } postgres",
            $"                && postgres.TableName == {RuntimeTypes.Literal(entity)} && postgres.ConstraintName is {filters})",
            "            {",
            "                var (field, code, message) = postgres.ConstraintName switch",
            "                {"
        ]);
        foreach (var r in rules)
        {
            var fn = r["fieldName"]!.GetValue<string>();
            var camel = char.ToLowerInvariant(fn[0]) + fn[1..];
            lines.Add($"                    {RuntimeTypes.Literal(r["constraintName"]!.GetValue<string>())} => ({RuntimeTypes.Literal(camel)}, {RuntimeTypes.Literal(r["errorCode"]!.GetValue<string>())}, {RuntimeTypes.Literal(r["message"]!.GetValue<string>())}),");
        }
        lines.AddRange([
            "                    _ => throw new InvalidOperationException(),",
            "                };",
            "                return Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] },",
            "                    extensions: new Dictionary<string, object?> { [\"errorCodes\"] =",
            "                        new Dictionary<string, string[]> { [field] = [code] } });",
            "            }"
        ]);
        return lines;
    }

    public static List<string> EmitCreateRequests(IReadOnlyList<JsonObject> creates)
    {
        var lines = new List<string>();
        foreach (var c in creates)
        {
            lines.Add("[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]");
            var args = string.Join(", ", (c["fields"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(f =>
                {
                    var ftype = f["type"]?.GetValue<string>() ?? "string";
                    var csType = SupportedScalarTypes.TryGetValue(ftype, out var specType) ? specType.RequestType : "string?";
                    return $"{csType} {f["name"]!.GetValue<string>()}";
                }));
            lines.Add($"internal sealed record Create{c["entity"]!.GetValue<string>()}Request({args});");
        }
        return lines;
    }

    public static JsonObject AddCreateOpenApi(JsonObject spec, JsonObject ir, IReadOnlyList<JsonObject> creates)
    {
        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var schemas = spec["components"]!["schemas"]!.AsObject();
        var paths = spec["paths"]!.AsObject();
        foreach (var c in creates)
        {
            var reqName = "Create" + c["entity"]!.GetValue<string>() + "Request";
            var props = new JsonObject();
            var reqs = new JsonArray();
            foreach (var f in (c["fields"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var wn = f["wireName"]!.GetValue<string>();
                var ftype = f["type"]?.GetValue<string>() ?? "string";
                var (oaType, oaFmt) = SupportedScalarTypes.TryGetValue(ftype, out var specType)
                    ? (specType.OpenApiType, specType.OpenApiFormat)
                    : ("string", (string?)null);
                if (f["required"]!.GetValue<bool>())
                {
                    var schema = new JsonObject { ["type"] = oaType };
                    if (oaFmt is not null) schema["format"] = oaFmt;
                    if (ftype == "string") { schema["minLength"] = 1; schema["pattern"] = "\\S"; }
                    props[wn] = schema;
                    reqs.Add(wn);
                }
                else
                {
                    var schema = new JsonObject { ["type"] = new JsonArray(oaType, "null") };
                    if (oaFmt is not null) schema["format"] = oaFmt;
                    props[wn] = schema;
                }
            }
            schemas[reqName] = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["properties"] = props, ["required"] = reqs };
            paths[c["path"]!.GetValue<string>()]!["post"] = new JsonObject
            {
                ["operationId"] = c["operationId"]!.GetValue<string>(),
                ["summary"] = c["name"]!.GetValue<string>(),
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["requestBody"] = new JsonObject
                {
                    ["required"] = true,
                    ["content"] = new JsonObject { ["application/json"] = new JsonObject { ["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/{reqName}" } } }
                },
                ["responses"] = new JsonObject
                {
                    ["201"] = new JsonObject { ["description"] = "Created", ["content"] = new JsonObject { ["application/json"] = new JsonObject { ["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/{prefix}{c["entity"]!.GetValue<string>()}" } } } },
                    ["400"] = new JsonObject { ["description"] = "Invalid record" },
                    ["401"] = new JsonObject { ["description"] = "Authentication required" },
                    ["403"] = new JsonObject { ["description"] = "Permission denied" }
                }
            };
        }
        return spec;
    }
}
