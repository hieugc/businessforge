"""Emit explicitly granted, workspace-bound text record updates with optimistic concurrency."""
import re
from runtime_generation import identifier, literal, pascal
from validated_creation import emit_constraint_guard, emit_validation_problem


def compile_updates(ir, queries, details, creates):
    read_by_path = {(item["entity"], item["path"]): item for item in details}
    create_by_entity = {item["entity"]: item for item in creates}
    operations = {item["operationId"].lower() for item in [*queries, *details, *creates]}
    seen = set()
    result = []
    for feature in sorted(ir["features"], key=lambda item: item["id"]):
        if feature.get("steps") != ["authorize", "validate", "update"]:
            continue

        def fail(reason):
            raise ValueError(f'{feature["id"]}: {reason}')

        api = feature.get("api") or {}
        path, operation = api.get("path"), api.get("operationId", "")
        name = feature.get("entityId")
        read, create = read_by_path.get((name, path)), create_by_entity.get(name)
        output = feature.get("output") or []
        if (not read or not create or feature.get("kind") != "crud" or
            feature.get("implementation") != "generated" or feature.get("scope") != "workspace" or
            feature.get("sideEffect") != "write" or api.get("method") != "PUT" or
            len(output) != 1 or output[0].get("typeRef") != name or
            output[0].get("collection") or not output[0].get("required")):
            fail("update requires explicit workspace write, a validated Create slice and matching detail GET")
        fields = create["fields"]
        inputs = feature.get("input") or []
        expected = {read["routeParameter"]: ("uuid", True)} | {
            field["wireName"]: ("string", field["required"]) for field in fields
        }
        actual = {field["name"]: (field["typeRef"], field["required"]) for field in inputs}
        if len(inputs) != len(expected) or actual != expected or any(field.get("collection") for field in inputs):
            fail("update parameters do not match the route key and writable fields")
        roles = sorted({matrix["roleId"] for matrix in ir["permissions"] for grant in matrix["grants"]
                       if grant["featureId"] == feature["id"] and grant["action"] == "Update"
                       and grant["scopeKind"] == "workspace"})
        if not roles or set(roles) - set(read["workspaceRoles"]):
            fail("update requires explicit workspace Update and companion Read grants")
        if (not re.fullmatch(r"[A-Za-z][A-Za-z0-9_.-]*", operation) or
            operation.lower() in operations or path.lower() in seen):
            fail("duplicate or invalid update route or operation ID")
        operations.add(operation.lower())
        seen.add(path.lower())
        result.append({"featureId": feature["id"], "name": feature["name"], "entity": identifier(name),
                       "path": path, "routePattern": read["routePattern"], "routeParameter": read["routeParameter"],
                       "operationId": operation, "primaryKey": read["primaryKey"], "fields": fields,
                       "workspaceRoles": roles, "readFeatureId": read["featureId"], "uniqueRules": create["uniqueRules"]})
    return result


def tag_values(update, variable):
    return ", ".join([f'{variable}.{update["primaryKey"]}'] + [
        f'{variable}.{field["name"]}' for field in update["fields"]])


def emit_update_lines(ir, updates):
    prefix = pascal(ir["projectId"])
    lines = []
    for update in updates:
        name = update["entity"]
        entity = prefix + name
        pk = update["primaryKey"]
        roles = " || ".join(f'user.IsInRole({literal(role)})' for role in update["workspaceRoles"])
        lines.extend([
            f'        app.MapPut({literal(update["routePattern"])}, async Task<IResult> (ClaimsPrincipal user, HttpContext http,',
            f'            [Microsoft.AspNetCore.Mvc.FromRoute(Name = {literal(update["routeParameter"])})] Guid businessKey,',
            f'            Create{name}Request input, {prefix}DbContext db, CancellationToken ct) =>',
            "        {",
            '            if (!Guid.TryParse(user.FindFirst("workspace_id")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId ||',
            f'                !({roles})) return Results.Forbid();',
            '            var supplied = http.Request.Headers.IfMatch;',
            '            if (supplied.Count == 0) return Results.StatusCode(428);',
            f'            var current = await db.Set<{entity}>().AsNoTracking().SingleOrDefaultAsync(r => r.{pk} == businessKey, ct);',
            '            if (current is null) return Results.NotFound();',
            f'            if (supplied.Count != 1 || !string.Equals(supplied[0], RecordTag({tag_values(update, "current")}), StringComparison.Ordinal))',
            '                return Results.StatusCode(412);',
            f'            var updated = new {entity}',
            '            {',
            f'                {pk} = businessKey,',
        ])
        for field in update["fields"]:
            prop = field["name"]
            value = f"input.{prop}?.Trim()" + (' ?? ""' if field["required"] else "")
            lines.append(f'                {prop} = {value},')
        unchanged = " && ".join(f'r.{f["name"]} == current.{f["name"]}' for f in update["fields"])
        lines.extend([
            '            };',
            f'            var failures = BusinessValidation.Validate{name}(updated);',
            *emit_validation_problem(),
            '            int written;',
        ])
        writes = [
            f'written = await db.Set<{entity}>().Where(r => r.{pk} == businessKey && {unchanged})',
            '    .ExecuteUpdateAsync(setters => setters',
        ]
        for field in update["fields"]:
            prop = field["name"]
            writes.append(f'        .SetProperty(r => r.{prop}, updated.{prop})')
        writes.append('        , ct);')
        lines.extend(emit_constraint_guard(update, writes))
        lines.extend([
            '            if (written != 1) return Results.StatusCode(412);',
            f'            http.Response.Headers.ETag = RecordTag({tag_values(update, "updated")});',
            '            return Results.Ok(updated);',
            f'        }}).WithName({literal(update["operationId"])}).RequireAuthorization();',
        ])
    return lines


def add_update_openapi(spec, ir, updates):
    for update in updates:
        path = spec["paths"][update["path"]]
        tag = {"schema": {"type": "string"}}
        path["get"]["responses"]["200"]["headers"] = {
            "ETag": tag,
            "X-BusinessForge-Can-Update": {
                "description": "Whether the authenticated actor may update this record",
                "schema": {"type": "boolean"},
            },
        }
        path["put"] = {
            "operationId": update["operationId"], "summary": update["name"], "security": [{"bearerAuth": []}],
            "parameters": [
                {"name": update["routeParameter"], "in": "path", "required": True,
                 "schema": {"type": "string", "format": "uuid"}},
                {"name": "If-Match", "in": "header", "required": True, "schema": {"type": "string"}},
            ],
            "requestBody": {"required": True, "content": {"application/json": {"schema":
                            {"$ref": "#/components/schemas/Create" + update["entity"] + "Request"}}}},
            "responses": {
                "200": {"description": "Updated", "headers": {"ETag": tag}, "content": {
                        "application/json": {"schema": {"$ref": "#/components/schemas/" + pascal(ir["projectId"]) + update["entity"]}}}},
                "400": {"description": "Invalid record"}, "401": {"description": "Authentication required"},
                "403": {"description": "Permission denied"}, "404": {"description": "Record not found"},
                "412": {"description": "Stale entity version"}, "428": {"description": "If-Match is required"},
            },
        }
    return spec
