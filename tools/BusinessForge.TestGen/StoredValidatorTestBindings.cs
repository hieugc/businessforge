using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BusinessForge.Application.Abstractions;

namespace BusinessForge.TestGen;

public sealed record StoredValidatorTestBinding(string EntityType, string Member, string Method, string InputLiteral, bool ExpectedValid);

internal static partial class StoredValidatorTestBindings
{
    internal static (DomainTestPlan Plan, Dictionary<string, StoredValidatorTestBinding> Bindings,
        List<ContractDiagnostic> Rejected) Bind(DomainTestPlan plan, JsonElement manifest, JsonElement capabilities)
    {
        var bindings = new Dictionary<string, StoredValidatorTestBinding>(StringComparer.Ordinal);
        var rejected = new List<ContractDiagnostic>();
        var groups = new List<DomainCaseGroup>();
        var validators = capabilities.TryGetProperty("validation", out var validation)
            ? Items(validation, "storedActionValidators").ToArray() : [];
        foreach (var group in plan.Groups)
        {
            var runnable = new List<DomainCaseSpec>();
            foreach (var test in group.Cases)
            {
                if (TryBind(test, plan.ProjectId, manifest, validators) is { } binding)
                {
                    bindings.Add(test.CaseId, binding);
                    runnable.Add(test);
                }
                else
                {
                    rejected.Add(new("UNSUPPORTED_TEST_CASE",
                        "No verified stored scalar validator binding and explicit numeric example.", test.CaseId));
                }
            }
            if (runnable.Count != 0) groups.Add(group with { Cases = runnable });
        }
        return (plan with { Groups = groups }, bindings, rejected);
    }

    private static StoredValidatorTestBinding? TryBind(
        DomainCaseSpec test, string projectId, JsonElement manifest, JsonElement[] validators)
    {
        if (test.RuleId is null || string.IsNullOrWhiteSpace(test.ExpectedCode) ||
            test.ExpectedState is not null || test.ExpectedValue is not null ||
            !Identifier().IsMatch(projectId) || !Identifier().IsMatch(test.EntityId)) return null;
        var rules = Items(manifest, "rules").Where(rule => Text(rule, "id") == test.RuleId &&
            Text(rule, "entityId") == test.EntityId && Text(rule, "featureId") == test.FeatureId).ToArray();
        if (rules.Length != 1 || Text(rules[0], "kind") is not ("minimum" or "maximum")) return null;
        var declared = Items(rules[0], "examples").Select((example, index) => (example, index))
            .Where(item => test.CaseId == $"{test.RuleId}_EX_{item.index + 1}").ToArray();
        if (declared.Length != 1 || declared[0].example.ValueKind != JsonValueKind.Object ||
            !declared[0].example.TryGetProperty("expectedValid", out var expected) ||
            expected.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return null;
        var fieldId = Text(rules[0], "fieldId");
        var entity = Items(manifest, "entities").FirstOrDefault(item => Text(item, "name") == test.EntityId);
        if (entity.ValueKind != JsonValueKind.Object || fieldId is null) return null;
        var field = Items(entity, "fields").FirstOrDefault(item => Text(item, "id") == fieldId ||
            (Text(item, "id") is null && fieldId == $"{test.EntityId}.{Text(item, "name")}"));
        if (field.ValueKind != JsonValueKind.Object || Text(field, "type") != "decimal" ||
            Text(field, "name") is not { } member || !Identifier().IsMatch(member)) return null;

        var matches = validators.Where(item => Text(item, "featureId") == test.FeatureId &&
            Text(item, "type") == "StoredBusinessActionValidation" &&
            Items(item, "ruleIds").Any(rule => rule.ValueKind == JsonValueKind.String && rule.GetString() == test.RuleId)).ToArray();
        if (matches.Length != 1 || Text(matches[0], "method") is not { } method || !Identifier().IsMatch(method)) return null;
        using var given = JsonDocument.Parse(test.GivenJson);
        if (given.RootElement.ValueKind != JsonValueKind.Object || Text(given.RootElement, "fieldId") != fieldId ||
            !given.RootElement.TryGetProperty("given", out var value) ||
            value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number)) return null;
        var type = char.ToUpperInvariant(projectId[0]) + projectId[1..] + test.EntityId;
        return new(type, member, method, number.ToString(CultureInfo.InvariantCulture) + "m", expected.GetBoolean());
    }

    private static IEnumerable<JsonElement> Items(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToArray() : [];

    private static string? Text(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();
}
