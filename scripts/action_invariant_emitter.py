"""Generate typed, fail-closed guards for explicitly scoped asynchronous rules."""
from pathlib import Path

from runtime_types import csharp_type, literal, pascal

_TEMPLATE = (Path(__file__).resolve().parents[1] /
             "src/BusinessForge.ModelGen/templates/backend/BusinessActionInvariantGate.cs.txt")


def action_invariant_policy(ir, feature, properties):
    types = {prop["name"]: prop["type"].removesuffix("?") for prop in properties}
    required, unsupported = [], []
    scoped = sorted((rule for rule in ir.get("rules", [])
                     if rule.get("featureId") == feature["id"]), key=lambda rule: rule["id"])
    for rule in scoped:
        field = rule.get("fieldName")
        if (not field or rule.get("validatorTarget") != "customAsync" or not rule.get("isAsync")
            or not rule.get("fixtureId") or types.get(pascal(field)) != csharp_type(rule["fieldType"], ir)):
            unsupported.append(rule["id"])
            continue
        required.append({"id": rule["id"], "field": field,
                         "code": rule["errorCode"], "message": rule["message"]})
    return {
        "invariantRules": required,
        "unsupportedInvariantRuleIds": unsupported,
        "invariantGateRequired": bool(scoped) or "validate" in (feature.get("steps") or []),
    }


def emit_invariant_gate(actions):
    lines = [_TEMPLATE.read_text(encoding="utf-8").rstrip(), "",
             "internal static class BusinessActionPolicies", "{",
             "    public static BusinessActionPolicy Get(string featureId) => featureId switch", "    {"]
    for action in actions:
        rules = [f'new({literal(rule["id"])}, {literal(rule["field"])}, {literal(rule["code"])}, {literal(rule["message"])})'
                 for rule in action["invariantRules"]]
        unsupported = list(map(literal, action["unsupportedInvariantRuleIds"]))
        required = "true" if action["invariantGateRequired"] else "false"
        lines.append(f'        {literal(action["featureId"])} => new({required}, '
                     f'[{", ".join(rules)}], [{", ".join(unsupported)}]),')
    lines.extend(['        _ => throw new InvalidOperationException($"Unknown action policy: {featureId}."),',
                  "    };", "}", ""])
    return lines
