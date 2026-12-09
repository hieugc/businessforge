"""Project typed custom actions into a fail-closed HTTP binding plan (no route activation)."""
import re

from runtime_types import pascal

_ROUTE = re.compile(r"(?P<head>/api(?:/[A-Za-z0-9_-]+)*)/(?P<key>\{[A-Za-z][A-Za-z0-9_]*\})/(?P<tail>[A-Za-z0-9_-]+)")


def compile_action_routes(ir, actions, enabled, occupied=()):
    """Bind only opted-in workspace actions whose authorized context can be carried end-to-end."""
    features = {feature["id"]: feature for feature in ir["features"]}
    by_id = {action["featureId"]: action for action in actions}
    if len(set(enabled)) != len(enabled):
        raise ValueError("Duplicate custom action activation")
    operations = {entry["operationId"].casefold() for entry in occupied}
    routes = {entry["path"].casefold() for entry in occupied}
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
                or route.casefold() in routes):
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
        operations.add(operation.casefold())
        routes.add(route.casefold())
        result.append({
            "featureId": feature_id, "operationId": operation, "path": route,
            "routePattern": match["head"] + "/{" + route_key + ":guid}/" + match["tail"],
            "routeParameter": route_key, "requestKey": request_key, "workspaceRoles": grants,
            "requestType": action["requestType"], "responseType": action["responseType"],
            "handlerInterface": action["handlerInterface"], "readinessVerifier": action["readinessVerifier"],
            "bodyFields": [item for item in action["input"] if item["name"] != request_key],
        })
    return result
