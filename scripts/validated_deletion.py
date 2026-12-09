"""Compile only explicitly authorized, optimistic DELETE for supported standalone records."""
import re

from runtime_types import literal, pascal
from validated_update import tag_values


def compile_deletes(ir, queries, details, creates, updates):
    by_path = {(item["entity"], item["path"]): item for item in updates}
    operations = {item["operationId"].lower() for item in [*queries, *details, *creates, *updates]}
    used_paths, result = set(), []
    for feature in sorted(ir["features"], key=lambda item: item["id"]):
        if feature.get("steps") != ["authorize", "delete"]:
            continue

        def fail(message):
            raise ValueError(f'{feature["id"]}: {message}')

        api = feature.get("api") or {}
        path, operation = api.get("path", ""), api.get("operationId", "")
        entity = feature.get("entityId")
        update = by_path.get((entity, path))
        if (not update or feature.get("kind") != "crud" or feature.get("implementation") != "generated"
                or feature.get("sideEffect") != "write" or feature.get("scope") != "workspace"
                or api.get("method") != "DELETE" or feature.get("output")):
            fail("delete requires an explicit workspace write, matching versioned GET/PUT, and no response body")
        inputs = feature.get("input") or []
        if (len(inputs) != 1 or inputs[0].get("name") != update["routeParameter"]
                or inputs[0].get("typeRef") != "uuid" or not inputs[0].get("required") or inputs[0].get("collection")):
            fail("delete requires one typed UUID route parameter")
        if any(entity in (r["from"], r["to"]) for r in ir.get("relationships", [])):
            fail("delete requires reviewed relationship behavior; cascading deletes are not generated")
        roles = sorted({matrix["roleId"] for matrix in ir["permissions"] for grant in matrix["grants"]
                        if grant["featureId"] == feature["id"] and grant["action"] == "Delete"
                        and grant["scopeKind"] == "workspace"})
        companion = next(item for item in details if item["featureId"] == update["readFeatureId"])
        if not roles or set(roles) - set(companion["workspaceRoles"]):
            fail("delete requires explicit workspace Delete and companion Read grants")
        if not re.fullmatch(r"[A-Za-z][A-Za-z0-9_.-]*", operation) or operation.lower() in operations or path.lower() in used_paths:
            fail("duplicate or invalid delete route or operation ID")
        operations.add(operation.lower())
        used_paths.add(path.lower())
        result.append({**update, "featureId": feature["id"], "name": feature["name"],
                       "workspaceRoles": roles, "operationId": operation})
    return result


def emit_delete_lines(ir, deletes):
    prefix = pascal(ir["projectId"])
    lines = []
    for delete in deletes:
        entity = prefix + delete["entity"]
        pk = delete["primaryKey"]
        roles = " || ".join(f'user.IsInRole({literal(role)})' for role in delete["workspaceRoles"])
        unchanged = " && ".join(f'r.{f["name"]} == current.{f["name"]}' for f in delete["fields"])
        lines.extend([
            f'        app.MapDelete({literal(delete["routePattern"])}, async Task<IResult> (ClaimsPrincipal user, HttpContext http,',
            f'            [Microsoft.AspNetCore.Mvc.FromRoute(Name = {literal(delete["routeParameter"])})] Guid businessKey,',
            f'            {prefix}DbContext db, CancellationToken ct) =>',
            "        {",
            '            if (!Guid.TryParse(user.FindFirst("workspace_id")?.Value, out var actorWorkspace) ||',
            f'                actorWorkspace != workspaceId || !({roles})) return Results.Forbid();',
            '            var supplied = http.Request.Headers.IfMatch;',
            '            if (supplied.Count == 0) return Results.StatusCode(428);',
            f'            var current = await db.Set<{entity}>().AsNoTracking().SingleOrDefaultAsync(r => r.{pk} == businessKey, ct);',
            '            if (current is null) return Results.NotFound();',
            f'            if (supplied.Count != 1 || !string.Equals(supplied[0], RecordTag({tag_values(delete, "current")}), StringComparison.Ordinal))',
            '                return Results.StatusCode(412);',
            f'            var count = await db.Set<{entity}>().Where(r => r.{pk} == businessKey && {unchanged}).ExecuteDeleteAsync(ct);',
            '            return count == 1 ? Results.NoContent() : Results.StatusCode(412);',
            f'        }}).WithName({literal(delete["operationId"])}).RequireAuthorization();',
        ])
    return lines


def add_delete_openapi(spec, deletes):
    for delete in deletes:
        spec["paths"][delete["path"]]["delete"] = {
            "operationId": delete["operationId"], "summary": delete["name"], "security": [{"bearerAuth": []}],
            "parameters": [
                {"name": delete["routeParameter"], "in": "path", "required": True,
                 "schema": {"type": "string", "format": "uuid"}},
                {"name": "If-Match", "in": "header", "required": True, "schema": {"type": "string"}},
            ],
            "responses": {"204": {"description": "Deleted"}, "401": {"description": "Authentication required"},
                          "403": {"description": "Permission denied"}, "404": {"description": "Record not found"},
                          "412": {"description": "Stale entity version"}, "428": {"description": "If-Match is required"}},
        }
    return spec
