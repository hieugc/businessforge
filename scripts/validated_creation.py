"""Compile opt-in validated create slices. Do not infer writes from an entity."""
from runtime_generation import identifier, literal, pascal
import re


def compile_creates(ir, queries, details):
    reads = {(q["entity"], q["path"]): q for q in queries}
    entities = {entity["name"]: entity for entity in ir["entities"]}
    operations = {item["operationId"].lower() for item in [*queries, *details]}
    creates, seen_routes = [], set()
    for feature in sorted(ir["features"], key=lambda item: item["id"]):
        if feature.get("steps") != ["authorize", "validate", "create"]:
            continue
        def fail(reason):
            raise ValueError(f'{feature["id"]}: {reason}')
        api = feature.get("api") or {}
        path, operation = api.get("path", ""), api.get("operationId", "")
        name = feature.get("entityId")
        entity = entities.get(name)
        outputs = feature.get("output") or []
        if (not entity or feature.get("implementation") != "generated" or feature.get("kind") != "crud"
            or feature.get("sideEffect") != "write" or feature.get("scope") != "workspace"
            or api.get("method") != "POST" or (name, path) not in reads
            or len(outputs) != 1 or outputs[0].get("typeRef") != name
            or outputs[0].get("collection") or not outputs[0].get("required")):
            fail("unsupported create contract; needs explicit write and companion GET with the same route")
        fields = {f["name"]: f for f in entity["fields"]}
        key = entity["primaryKey"]
        if key not in fields or fields[key]["type"] != "uuid":
            fail("create requires a server-assigned UUID key")
        writable = {field: info for field, info in fields.items() if field != key}
        inputs = feature.get("input") or []
        names = [pascal(item["name"]) for item in inputs]
        if len(names) != len(writable) or set(names) != set(writable):
            fail("create input must match the writable scalar fields exactly")
        if any(field["type"] != "string" or field.get("unique") for field in writable.values()):
            fail("create pilot only supports non-unique scalar strings")
        if any(item["typeRef"] != "string" or item.get("collection") or
               item.get("required") != writable[prop]["required"] for prop, item in zip(names, inputs)):
            fail("create inputs must match the entity field types and required flags")
        if not any(f["required"] for f in writable.values()):
            fail("create pilot requires at least one required string")
        rules = [rule for rule in ir.get("rules", []) if rule.get("entityName") == name or
                 rule.get("entityId") in (name, entity["stableId"])]
        required_rules = {rule.get("fieldName") for rule in rules if rule.get("kind") == "required" and
                          rule.get("fieldType") == "string" and not rule.get("featureId")}
        if required_rules != {field for field, info in writable.items() if info["required"]} or any(
            rule.get("kind") != "required" or rule.get("featureId") for rule in rules
        ):
            fail("create has an unsupported validation rule")
        roles = sorted({matrix["roleId"] for matrix in ir["permissions"] for grant in matrix["grants"]
                       if grant["featureId"] == feature["id"] and grant["action"] == "Create" and
                          grant["scopeKind"] == "workspace"})
        if not roles or set(roles) - set(reads[(name, path)]["workspaceRoles"]):
            fail("create requires explicit workspace Create and companion List grants")
        if not re.fullmatch(r"[A-Za-z][A-Za-z0-9_.-]*", operation) or operation.lower() in operations or path.lower() in seen_routes:
            fail("duplicate or invalid create route or operation ID")
        operations.add(operation.lower())
        seen_routes.add(path.lower())
        creates.append({"featureId": feature["id"], "name": feature["name"], "entity": identifier(name),
                        "path": path, "operationId": operation, "primaryKey": identifier(key), "workspaceRoles": roles,
                        "fields": [{"name": identifier(prop), "wireName": prop[0].lower() + prop[1:],
                                    "required": writable[prop]["required"]} for prop in names]})
    return creates


def emit_create_lines(ir, creates):
    prefix = pascal(ir["projectId"])
    lines = []
    for create in creates:
        name = create["entity"]
        entity = prefix + name
        roles = " || ".join(f'user.IsInRole({literal(role)})' for role in create["workspaceRoles"])
        lines.extend([
            f'        app.MapPost({literal(create["path"])}, async Task<IResult> (ClaimsPrincipal user, Create{name}Request input, {prefix}DbContext db, CancellationToken ct) =>',
            "        {",
            '            if (!Guid.TryParse(user.FindFirst("workspace_id")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId ||',
            f'                !({roles})) return Results.Forbid();',
            f'            var entity = new {entity}', '            {',
            f'                {create["primaryKey"]} = Guid.NewGuid(),',
        ])
        for field in create["fields"]:
            prop = field["name"]
            value = f"input.{prop}?.Trim()" + (' ?? ""' if field["required"] else "")
            lines.append(f"                {prop} = {value},")
        lines.extend([
            "            };",
            f"            var failures = BusinessValidation.Validate{name}(entity);",
            "            if (failures.Count > 0) return Results.ValidationProblem(failures",
            "                .GroupBy(f => JsonNamingPolicy.CamelCase.ConvertName(f.Field), StringComparer.Ordinal)",
            "                .ToDictionary(group => group.Key, group => group.Select(f => f.Message).ToArray()));",
            f"            db.Set<{entity}>().Add(entity);",
            "            await db.SaveChangesAsync(ct);",
            "            return Results.Json(entity, statusCode: 201);",
            f'        }}).WithName({literal(create["operationId"])}).RequireAuthorization();',
        ])
    return lines


def emit_create_requests(creates):
    return [
        line for create in creates for line in (
            "[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]",
            f'internal sealed record Create{create["entity"]}Request(' +
            ", ".join("string? " + field["name"] for field in create["fields"]) + ");"
        )
    ]


def add_create_openapi(spec, ir, creates):
    for create in creates:
        fields = create["fields"]
        name = "Create" + create["entity"] + "Request"
        spec["components"]["schemas"][name] = {
            "type": "object", "additionalProperties": False,
            "properties": {f["wireName"]: ({"type": "string", "minLength": 1, "pattern": "\\S"} if f["required"]
                            else {"type": ["string", "null"]}) for f in fields},
            "required": [f["wireName"] for f in fields if f["required"]],
        }
        spec["paths"][create["path"]]["post"] = {
            "operationId": create["operationId"], "summary": create["name"],
            "security": [{"bearerAuth": []}],
            "requestBody": {"required": True, "content": {"application/json": {"schema": {"$ref": "#/components/schemas/" + name}}}},
            "responses": {"201": {"description": "Created", "content": {"application/json":
                {"schema": {"$ref": "#/components/schemas/" + pascal(ir["projectId"]) + create["entity"]}}}},
                "400": {"description": "Invalid record"}, "401": {"description": "Authentication required"},
                "403": {"description": "Permission denied"}},
        }
    return spec
