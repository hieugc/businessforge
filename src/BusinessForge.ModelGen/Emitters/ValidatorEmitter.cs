using System.Globalization;
using System.Text;
using System.Text.Json;
using BusinessForge.ModelGen.Binding;
using BusinessForge.ModelGen.IR;

namespace BusinessForge.ModelGen.Emitters;

// Tasks: BE-04
/// <summary>
/// Emits deterministic FluentValidation validators, unique-constraint domain error maps,
/// and fail-closed asynchronous action invariant guards from canonical RuleContract metadata.
/// </summary>
internal sealed class ValidatorEmitter : IGeneratedValidatorEmitter
{
    public BackendEmission Emit(
        FeatureContract feature,
        IReadOnlyList<RuleContract> rules,
        IReadOnlyList<PlannedOutput> outputs)
    {
        ArgumentNullException.ThrowIfNull(feature);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(outputs);

        var diagnostics = new List<PlanDiagnostic>();
        var scopedRules = rules
            .Where(r => string.Equals(r.FeatureId, feature.Id, StringComparison.Ordinal)
                || (r.FeatureId is null && feature.EntityId is not null
                    && string.Equals(r.EntityId, feature.EntityId, StringComparison.Ordinal)))
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        var featurePascal = ToPascal(feature.Name);
        var requestType = $"{featurePascal}Request";
        var validatorPath = ResolveOutputPath(outputs, "validation", $"src/App.Application/Validation/{featurePascal}Validator.g.cs");

        var fluentRules = new List<RuleContract>();
        var uniqueRules = new List<RuleContract>();
        var asyncRules = new List<RuleContract>();

        foreach (var rule in scopedRules)
        {
            if (rule.IsAsync || string.Equals(rule.ValidatorTarget, "customAsync", StringComparison.Ordinal))
            {
                if (rule.RequiresFixture && string.IsNullOrWhiteSpace(rule.FixtureId))
                {
                    diagnostics.Add(new PlanDiagnostic(
                        "MISSING_ASYNC_FIXTURE",
                        "Error",
                        $"Asynchronous rule '{rule.Id}' requires a FixtureId.",
                        $"Declare fixtureId on rule '{rule.Id}' before generating."));
                    continue;
                }
                if (!string.Equals(rule.ValidatorTarget, "customAsync", StringComparison.Ordinal))
                {
                    diagnostics.Add(new PlanDiagnostic(
                        "UNSUPPORTED_ASYNC_RULE",
                        "Error",
                        $"Rule '{rule.Id}' has unsupported async target '{rule.ValidatorTarget}'.",
                        "Set validatorTarget to 'customAsync' or make the rule synchronous."));
                    continue;
                }
                asyncRules.Add(rule);
                continue;
            }

            if (string.Equals(rule.Kind, "unique", StringComparison.Ordinal)
                || string.Equals(rule.ValidatorTarget, "databaseUnique", StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(rule.ConstraintName))
                {
                    diagnostics.Add(new PlanDiagnostic(
                        "MISSING_CONSTRAINT_NAME",
                        "Error",
                        $"Unique rule '{rule.Id}' must declare ConstraintName.",
                        $"Add constraintName to rule '{rule.Id}' so PostgreSQL 23505 maps to '{rule.ErrorCode}'."));
                    continue;
                }
                uniqueRules.Add(rule);
                continue;
            }

            if (string.Equals(rule.ValidatorTarget, "fluentValidation", StringComparison.Ordinal)
                || rule.Kind is "required" or "email" or "minimum" or "maximum")
            {
                fluentRules.Add(rule);
            }
            else
            {
                diagnostics.Add(new PlanDiagnostic(
                    "UNSUPPORTED_VALIDATION_RULE",
                    "Error",
                    $"Rule '{rule.Id}' kind '{rule.Kind}' target '{rule.ValidatorTarget}' is unsupported.",
                    "Use a supported scalar/FluentValidation/databaseUnique/customAsync rule."));
            }
        }

        if (diagnostics.Count > 0)
        {
            return new BackendEmission(new Dictionary<string, string>(StringComparer.Ordinal), diagnostics);
        }

        var source = BuildValidatorSource(feature, featurePascal, requestType, fluentRules, uniqueRules, asyncRules);
        var emitted = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [validatorPath] = source,
        };
        return new BackendEmission(emitted, diagnostics);
    }

    private static string ResolveOutputPath(IReadOnlyList<PlannedOutput> outputs, string hint, string fallback)
    {
        var match = outputs.FirstOrDefault(o =>
            o.Owner == "Generated"
            && (o.RelativePath.Contains(hint, StringComparison.OrdinalIgnoreCase)
                || o.ContentKind.Contains(hint, StringComparison.OrdinalIgnoreCase)));
        return match?.RelativePath ?? fallback;
    }

    private static string BuildValidatorSource(
        FeatureContract feature,
        string featurePascal,
        string requestType,
        IReadOnlyList<RuleContract> fluentRules,
        IReadOnlyList<RuleContract> uniqueRules,
        IReadOnlyList<RuleContract> asyncRules)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"// <auto-generated feature=\"{Escape(feature.Id)}\" />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Threading;");
        sb.AppendLine("using System.Threading.Tasks;");
        sb.AppendLine("using FluentValidation;");
        sb.AppendLine();
        sb.AppendLine("namespace App.Application.Validation;");
        sb.AppendLine();
        sb.AppendLine($"public sealed class {featurePascal}Validator : AbstractValidator<{requestType}>");
        sb.AppendLine("{");
        sb.AppendLine($"    public {featurePascal}Validator()");
        sb.AppendLine("    {");
        foreach (var rule in fluentRules)
        {
            var expr = BuildFluentRuleExpression(rule);
            sb.AppendLine($"        {expr}");
        }
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    public IReadOnlyList<BusinessValidationFailure> ValidateFailures({requestType} request)");
        sb.AppendLine("    {");
        sb.AppendLine("        var errors = Validate(request).Errors;");
        sb.AppendLine("        return errors.ConvertAll(e => new BusinessValidationFailure(");
        sb.AppendLine("            e.CustomState as string ?? string.Empty, e.PropertyName, e.ErrorCode, e.ErrorMessage));");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"public static class {featurePascal}UniqueConstraintErrors");
        sb.AppendLine("{");
        sb.AppendLine("    public static readonly IReadOnlyDictionary<string, BusinessValidationFailure> ByConstraint =");
        sb.AppendLine("        new Dictionary<string, BusinessValidationFailure>(StringComparer.Ordinal)");
        sb.AppendLine("        {");
        foreach (var rule in uniqueRules)
        {
            var field = rule.FieldName ?? rule.FieldId ?? string.Empty;
            sb.AppendLine($"            [\"{Escape(rule.ConstraintName!)}\"] = new(\"{Escape(rule.Id)}\", \"{Escape(field)}\", \"{Escape(rule.ErrorCode)}\", \"{Escape(rule.Message)}\"),");
        }
        sb.AppendLine("        };");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"public interface I{featurePascal}AsyncInvariant");
        sb.AppendLine("{");
        sb.AppendLine("    string RuleId { get; }");
        sb.AppendLine($"    Task<bool> IsSatisfiedAsync({requestType} request, CancellationToken cancellationToken);");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"public static class {featurePascal}AsyncInvariants");
        sb.AppendLine("{");
        sb.AppendLine("    public static readonly IReadOnlyList<BusinessValidationFailure> DeclaredRules =");
        sb.AppendLine("    [");
        foreach (var rule in asyncRules)
        {
            var field = rule.FieldName ?? rule.FieldId ?? string.Empty;
            sb.AppendLine($"        new(\"{Escape(rule.Id)}\", \"{Escape(field)}\", \"{Escape(rule.ErrorCode)}\", \"{Escape(rule.Message)}\"),");
        }
        sb.AppendLine("    ];");
        sb.AppendLine("}");
        return sb.ToString().Replace("\r\n", "\n");
    }

    private static string BuildFluentRuleExpression(RuleContract rule)
    {
        if (!string.IsNullOrWhiteSpace(rule.GeneratedFragment))
        {
            var trimmed = rule.GeneratedFragment.Trim().TrimEnd(';');
            return $"{trimmed}.WithState(_ => \"{Escape(rule.Id)}\");";
        }
        var prop = ToPascal(rule.FieldName ?? rule.FieldId ?? "Value");
        var clause = rule.Kind switch
        {
            "required" => "NotEmpty()",
            "email" => "EmailAddress()",
            "minimum" => $"GreaterThanOrEqualTo({FormatOperand(rule.Operand)})",
            "maximum" => $"LessThanOrEqualTo({FormatOperand(rule.Operand)})",
            _ => "NotNull()",
        };
        return $"RuleFor(x => x.{prop}).{clause}.WithErrorCode(\"{Escape(rule.ErrorCode)}\").WithMessage(\"{Escape(rule.Message)}\").WithState(_ => \"{Escape(rule.Id)}\");";
    }

    private static string FormatOperand(JsonElement? operand)
    {
        if (operand is null || operand.Value.ValueKind != JsonValueKind.Number) return "0";
        return operand.Value.GetRawText();
    }

    private static string ToPascal(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Value";
        return char.ToUpperInvariant(value[0]) + value[1..];
    }

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
}
