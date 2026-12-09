"""Adapt bound RuleContract fragments to executable FluentValidation classes."""
import json

# Apache-2.0; net8.0 asset supports our net10.0 target and has no dependencies.
FLUENTVALIDATION_VERSION = "12.1.1"


def uses_fluent_validation(ir, entities):
    return {
        (rule.get("entityName") or rule.get("entityId"))
        for rule in ir.get("rules", [])
        if rule.get("kind") == "email" and not rule.get("featureId")
        and (rule.get("entityName") or rule.get("entityId")) in entities
    }


def emit_fluent_validator(entity_type, method, rules, validator_name=None):
    name = validator_name or entity_type + "Validator"
    lines = [
        f"    private static readonly {name} {method}Rules = new();",
        f"    public static IReadOnlyList<BusinessValidationFailure> {method}({entity_type} entity)",
        "    {",
        f"        var failures = {method}Rules.Validate(entity).Errors;",
        "        return failures.ConvertAll(failure => new BusinessValidationFailure(",
        "            (string)failure.CustomState!, failure.PropertyName, failure.ErrorCode, failure.ErrorMessage));",
        "    }",
        f"    private sealed class {name} : AbstractValidator<{entity_type}>",
        "    {",
        f"        public {name}()",
        "        {",
    ]
    for rule in rules:
        fragment = rule["generatedFragment"]
        if not fragment.endswith(";"):
            raise ValueError("Expected a bound FluentValidation rule fragment")
        lines.append("            " + fragment[:-1] + ".WithState(_ => " + json.dumps(rule["id"]) + ");")
    lines.extend(["        }", "    }", ""])
    return lines
