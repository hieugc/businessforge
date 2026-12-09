"""Project typed custom actions into a fail-closed HTTP binding plan (no route activation)."""
import re

from pathlib import Path

from runtime_types import literal, pascal

_TEMPLATE = Path(__file__).resolve().parents[1] / "src/BusinessForge.ModelGen/templates/backend/BusinessActionEndpoints.cs.txt"
_SLOT = re.compile(r"\{[^{}]+\}")

def _route_shape(route):
    return _SLOT.sub("{}", route).rstrip("/").casefold()


_ROUTE = re.compile(r"(?P<head>/api(?:/[A-Za-z0-9_-]+)*)/(?P<key>\{[A-Za-z][A-Za-z0-9_]*\})/(?P<tail>[A-Za-z0-9_-]+)")


def compile_action_routes(ir, actions, enabled, occupied=()):
    """Bind only opted-in workspace actions whose authorized context can be carried end-to-end."""
    if not enabled:
        return []
    features = {feature["id"]: feature for feature in ir["features"]}
    by_id = {action["featureId"]: action for action in actions}
    if len(set(enabled)) != len(enabled):
        raise ValueError("Duplicate custom action activation")
    operations = {entry["operationId"].casefold() for entry in occupied}
    routes = {_route_shape(entry["path"]) for entry in occupied}
    result = []
    for feature_id in sorted(enabled):
        action, feature = by_id.get(feature_id), features.get(feature_id)

        def reject(reason):
            raise ValueError(f"{feature_id}: {reason}")

        if not action or not feature:
            reject("activation is not a known compiled custom action")
        api = action["api"]
        route = api.get("path") or ""
        operation = api.get("operationId") or ""
        match = _ROUTE.fullmatch(route)
        if (not match or api.get("method") != "POST" or feature.get("scope") != "workspace"
                or feature.get("sideEffect") != "write" or operation.casefold() in operations
                or _route_shape(route) in routes):
            reject("HTTP actions require a unique explicit POST with a UUID route key in workspace scope")
        route_key = match["key"][1:-1]
        parameters = {item["name"]: item["type"] for item in action["input"]}
        request_key = pascal(route_key)
        if parameters.get(request_key) != "Guid":
            reject("the route key must be a required Guid in the typed request")
        if action["unsupportedInvariantRuleIds"] or (action["invariantGateRequired"] and not action["invariantRules"]):
            reject("every required invariant needs an executable binding before HTTP activation")
        grants = sorted({entry["roleId"] for entry in ir["permissions"] for grant in entry["grants"]
                         if grant["featureId"] == feature_id and grant["action"] == "Execute"
                         and grant["scopeKind"] == "workspace"})
        if not grants:
            reject("workspace Execute permission must be declared for this action")
        body = [item for item in action["input"] if item["name"] != request_key]
        if not body or any(item["type"] not in ("Guid", "string") for item in body):
            reject("action HTTP body requires supported, required scalar fields (UUID or string)")
        operations.add(operation.casefold())
        routes.add(_route_shape(route))
        result.append({
            "featureId": feature_id, "operationId": operation, "path": route,
            "routePattern": match["head"] + "/{" + route_key + ":guid}/" + match["tail"],
            "routeParameter": route_key, "requestKey": request_key, "workspaceRoles": grants,
            "requestType": action["requestType"], "responseType": action["responseType"],
            "handlerInterface": action["handlerInterface"], "readinessVerifier": action["readinessVerifier"],
            "bodyFields": body, "requestFields": [item["name"] for item in action["input"]],
        })
    return result


def append_action_endpoints(registration, bindings):
    """Emit hosting extensions; generated Program never calls them by default."""
    if not bindings:
        return registration
    usings, template = _TEMPLATE.read_text(encoding="utf-8").split("// @BODY@@\n", 1)
    preflight, mappings, bodies = [], [], []
    for binding in bindings:
        request = binding["requestType"]
        response = binding["responseType"]
        dto = request + "HttpBody"
        field_args = ", ".join(f'[property: JsonRequired] {f["type"]} {f["name"]}' for f in binding["bodyFields"])
        bodies.append(f"    private sealed record {dto}({field_args});")
        args = ", ".join("id" if f == binding["requestKey"] else "body." + f for f in binding["requestFields"])
        invalid = " || ".join(
            f'body.{f["name"]} == Guid.Empty' if f["type"] == "Guid" else f'body.{f["name"]} is null'
            for f in binding["bodyFields"]
        )
        roles = ", ".join(literal(role) for role in binding["workspaceRoles"])
        preflight.append(f'        app.Services.{binding["readinessVerifier"]}();')
        mappings.extend([
            f'        app.MapPost({literal(binding["routePattern"])}, (HttpContext http, CancellationToken ct) =>',
            f'            Invoke<{dto}, {request}, {response}>(http, workspace,',
            f'                RouteKey(http, {literal(binding["routeParameter"])}),',
            f'                {literal(binding["featureId"])}, [{roles}],',
            f'                (id, body) => {invalid} ? null : new {request}({args}), ct))',
            f'            .WithName({literal(binding["operationId"])}).RequireAuthorization();',
        ])
    preamble, rest = registration.split("using System;", 1)
    return preamble + "#nullable enable\n" + usings + "using System;\nusing System.Threading;\nusing System.Threading.Tasks;" + rest + (
        template.replace("@@preflight@@", "\n".join(preflight))
        .replace("@@mappings@@", "\n".join(mappings)).replace("@@bodies@@", "\n".join(bodies))
    )


def _bind_workspace_assignment(ir, actions, occupied, ef_source):
    from assign_lead_store_emitter import WORKSPACE_STEPS

    fid = "CRM.LEADS.ASSIGN"
    feature = next((entry for entry in ir["features"] if entry["id"] == fid), {})
    action = next((entry for entry in actions if entry["featureId"] == fid), {})
    path, operation = "/api/leads/{leadId}/assign", "crm_leads_assign"
    expected_api = {"path": path, "operationId": operation, "method": "POST"}
    editor_roles = {matrix["roleId"] for matrix in ir["permissions"] for grant in matrix["grants"]
                    if grant["featureId"] == fid and grant["action"] == "Execute"
                    and grant["scopeKind"] == "workspace"}
    api = action.get("api", {})
    if (ir["projectId"] != "crm" or feature.get("steps") != WORKSPACE_STEPS or
            any(api.get(key) != value for key, value in expected_api.items()) or
            editor_roles != {"Editor"} or "class AssignLeadPostgresStore(" not in ef_source or
            action.get("unsupportedInvariantRuleIds") != ["LEAD_AMOUNT_MIN"] or action.get("invariantRules") or
            any(_route_shape(item["path"]) == _route_shape(path) or item["operationId"].casefold() == operation
                for item in occupied)):
        raise ValueError(f"{fid}: requires the reviewed workspace assignment, Editor Execute and transactional amount gate")
    version_route = "/api/leads/{leadId}/assignment-version"
    if any(_route_shape(item["path"]) == _route_shape(version_route) or
           item["operationId"].casefold() == "crm_leads_assignment_version" for item in occupied):
        raise ValueError(f"{fid}: assignment version route collision")
    return {"featureId": fid, "operationId": operation, "path": path, "versionPath": version_route,
            "workspaceRoles": ["Editor"], "versionHeader": "If-Match", "directory": "ControlApi"}


def emit_action_web(stage, web_project, ir, actions, enabled, generated, crm_crud_specs, *, has_queries, ef_source=""):
    """Compose the planned App.Web outputs; keep the specialized transaction out of the generic DI bypass."""
    from generation_artifacts import add_package, write
    from runtime_http import emit_program
    from runtime_generation import emit_action_registration

    occupied = [*generated, *({"path": spec[1], "operationId": spec[2]} for spec in crm_crud_specs)]
    assignment = "CRM.LEADS.ASSIGN" in enabled
    if len(set(enabled)) != len(enabled):
        raise ValueError("Duplicate custom action activation")
    dedicated = _bind_workspace_assignment(ir, actions, occupied, ef_source) if assignment else None
    if dedicated and not has_queries:
        raise ValueError("The workspace assignment requires the CRM workspace host")
    if dedicated:
        occupied.extend([dedicated, {"path": dedicated["versionPath"], "operationId": "crm_leads_assignment_version"}])
    routes = compile_action_routes(ir, actions, [aid for aid in enabled if aid != "CRM.LEADS.ASSIGN"], occupied)
    if actions:
        registration = append_action_endpoints(emit_action_registration(actions), routes)
        if dedicated:
            template = _TEMPLATE.with_name("CrmWorkspaceAssignment.cs.txt").read_text(encoding="utf-8")
            usings, body = template.split("// @BODY@@\n", 1)
            before, after = registration.split("using System;", 1)
            if not routes:
                before += "#nullable enable\n"
            # The opt-in slices share one planned source output without duplicating using directives.
            first_line, _, rest = before.partition("\n")
            registration = first_line + "\n" + rest + usings + "using System;" + after + body
            lines = registration.splitlines(keepends=True)
            seen = set()
            registration = "".join(line for line in lines
                                   if not line.startswith("using ") or not (line in seen or seen.add(line)))
        write(stage, "src/App.Web/BusinessActionHandlerRegistration.g.cs", registration)
    if has_queries or routes:
        add_package(web_project, "Microsoft.AspNetCore.Authentication.JwtBearer", "10.0.0")
    write(stage, "src/App.Web/Program.cs", emit_program(
        ir["projectId"], has_queries, bool(actions), action_startup=bool(routes), workspace_assignment=assignment))
    return [*routes, dedicated] if dedicated else routes

def add_workspace_assignment_openapi(spec, routes):
    """Describe the opt-in assignment and the ETag read path, not dormant routes."""
    binding = next((route for route in routes if route.get("directory") == "ControlApi"), None)
    if not binding:
        return
    uuid = {"type": "string", "format": "uuid"}
    key = {"name": "leadId", "in": "path", "required": True, "schema": uuid}
    defaults = {str(code): {"description": label} for code, label in (
        (400, "Invalid request"), (401, "ControlApi login required"), (403, "Editor workspace access required"),
        (404, "Lead not found"), (422, "Owner is not eligible"), (503, "Directory or persistence unavailable"),
    )}
    success = {"description": "Success", "headers": {"ETag": {"schema": {"type": "string"}}}}
    owner = {"name": "ownerId", "in": "query", "required": True, "schema": uuid}
    version = {"name": "If-Match", "in": "header", "required": True, "schema": {"type": "string"}}
    spec["paths"].setdefault(binding["versionPath"], {})["get"] = {
        "operationId": "crm_leads_assignment_version", "security": [{"bearerAuth": []}],
        "parameters": [key, owner], "responses": {"204": success, **defaults},
    }
    spec["paths"].setdefault(binding["path"], {})["post"] = {
        "operationId": binding["operationId"], "security": [{"bearerAuth": []}],
        "parameters": [key, version], "requestBody": {"required": True, "content": {"application/json": {"schema": {
            "type": "object", "required": ["ownerId"], "additionalProperties": False, "properties": {"ownerId": uuid},
        }}}},
        "responses": {"204": success, **defaults, "412": {"description": "Stale version"},
                      "415": {"description": "JSON required"}, "428": {"description": "If-Match required"}},
    }
