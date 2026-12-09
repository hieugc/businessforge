using System.Text.Json;
using BusinessForge.ModelGen.Binding;
using BusinessForge.ModelGen.Emitters;
using BusinessForge.ModelGen.IR;
using FluentAssertions;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Emitters;

public sealed class ValidatorEmitterTests
{
    private static FeatureContract CreateLeadCreateFeature() => new(
        "CRM.LEADS.CREATE",
        "CreateLead",
        "Lead",
        "crud",
        "generated",
        [],
        [],
        [],
        new FeatureApiProjection("POST", "/api/leads", "crm_leads_create"),
        ["authorize", "validate", "create"],
        "1.0",
        false,
        "write",
        "workspace",
        "CreateLeadHandler",
        "business/projects/crm.json");

    [Fact]
    public void Emit_EmitsFluentValidationEmailRequiredAndUniqueConstraintMapDeterministically()
    {
        var emitter = new ValidatorEmitter();
        var feature = CreateLeadCreateFeature();
        var minOperand = JsonSerializer.SerializeToElement(0);
        IReadOnlyList<RuleContract> rules =
        [
            new("R-NAME-REQ", "Lead", null, "lead-name", "Name", "string", "required", null, false,
                "LEAD_NAME_REQUIRED", "Lead name is required.", "fluentValidation", null, null, false, []),
            new("R-EMAIL-FMT", "Lead", null, "lead-email", "Email", "string", "email", null, false,
                "LEAD_EMAIL_INVALID", "Email must be valid.", "fluentValidation", null, null, false, []),
            new("R-AMOUNT-MIN", "Lead", null, "lead-amount", "Amount", "decimal", "minimum", minOperand, false,
                "LEAD_AMOUNT_MIN", "Amount must be >= 0.", "fluentValidation", null, null, false, []),
            new("R-EMAIL-UNIQ", "Lead", null, "lead-email", "Email", "string", "unique", null, false,
                "LEAD_EMAIL_DUPLICATE", "Email already exists.", "databaseUnique", "UX_Lead_Email", null, false, []),
        ];

        var first = emitter.Emit(feature, rules, []);
        var second = emitter.Emit(feature, rules, []);

        first.Diagnostics.Should().BeEmpty();
        first.SourceByRelativePath.Should().ContainKey("src/App.Application/Validation/CreateLeadValidator.g.cs");
        var code = first.SourceByRelativePath["src/App.Application/Validation/CreateLeadValidator.g.cs"];
        code.Should().Be(second.SourceByRelativePath["src/App.Application/Validation/CreateLeadValidator.g.cs"]);
        code.Should().Contain("RuleFor(x => x.Name).NotEmpty()");
        code.Should().Contain("RuleFor(x => x.Email).EmailAddress()");
        code.Should().Contain("RuleFor(x => x.Amount).GreaterThanOrEqualTo(0)");
        code.Should().Contain("[\"UX_Lead_Email\"] = new(\"R-EMAIL-UNIQ\", \"Email\", \"LEAD_EMAIL_DUPLICATE\"");
    }

    [Fact]
    public void Emit_FailsClosedWhenAsyncRuleMissingFixtureOrUniqueRuleMissingConstraintName()
    {
        var emitter = new ValidatorEmitter();
        var feature = CreateLeadCreateFeature();
        IReadOnlyList<RuleContract> badRules =
        [
            new("R-ASYNC-NOFIX", "Lead", "CRM.LEADS.CREATE", "lead-email", "Email", "string", "custom", null, true,
                "LEAD_ASYNC_ERR", "Async check failed.", "customAsync", null, null, true, []),
            new("R-UNIQ-NOCONST", "Lead", null, "lead-email", "Email", "string", "unique", null, false,
                "LEAD_EMAIL_DUPLICATE", "Email already exists.", "databaseUnique", null, null, false, []),
        ];

        var result = emitter.Emit(feature, badRules, []);

        result.SourceByRelativePath.Should().BeEmpty();
        result.Diagnostics.Select(d => d.Code).Should().BeEquivalentTo(["MISSING_ASYNC_FIXTURE", "MISSING_CONSTRAINT_NAME"]);
    }

    [Fact]
    public void Emit_EmitsAsyncInvariantMetadataWhenFixtureAndCustomAsyncTargetPresent()
    {
        var emitter = new ValidatorEmitter();
        var feature = CreateLeadCreateFeature();
        IReadOnlyList<RuleContract> rules =
        [
            new("R-ASYNC-OK", "Lead", "CRM.LEADS.CREATE", "lead-email", "Email", "string", "custom", null, true,
                "LEAD_BLOCKED_DOMAIN", "Domain blocked by external policy.", "customAsync", null, "fix-domain", true, []),
        ];

        var result = emitter.Emit(feature, rules, []);

        result.Diagnostics.Should().BeEmpty();
        var code = result.SourceByRelativePath["src/App.Application/Validation/CreateLeadValidator.g.cs"];
        code.Should().Contain("public interface ICreateLeadAsyncInvariant");
        code.Should().Contain("new(\"R-ASYNC-OK\", \"Email\", \"LEAD_BLOCKED_DOMAIN\"");
    }

    [Fact]
    public void BusinessValidationEmitter_EmitsDeterministicParityForRequiredEmailMinMaxUniqueAndStoredAction()
    {
        var irJson = """
        {
          "projectId": "crm",
          "entities": [
            { "name": "Lead" }
          ],
          "features": [
            { "id": "CRM.LEADS.ASSIGN", "name": "AssignLead", "kind": "action", "implementation": "custom", "entityId": "Lead" }
          ],
          "rules": [
            { "id": "LEAD_NAME_REQ", "entityName": "Lead", "fieldName": "Name", "fieldType": "string", "kind": "required", "errorCode": "LEAD_NAME_REQUIRED", "message": "Name is required.", "validatorTarget": "fluentValidation", "generatedFragment": "RuleFor(x => x.Name).NotEmpty().WithErrorCode(\"LEAD_NAME_REQUIRED\").WithMessage(\"Name is required.\");" },
            { "id": "LEAD_EMAIL_FMT", "entityName": "Lead", "fieldName": "Email", "fieldType": "string", "kind": "email", "errorCode": "LEAD_EMAIL_INVALID", "message": "Email invalid.", "validatorTarget": "fluentValidation", "generatedFragment": "RuleFor(x => x.Email).EmailAddress().WithErrorCode(\"LEAD_EMAIL_INVALID\").WithMessage(\"Email invalid.\");" },
            { "id": "LEAD_AMOUNT_MAX", "entityName": "Lead", "fieldName": "Amount", "fieldType": "decimal", "kind": "maximum", "operand": 1000, "errorCode": "LEAD_AMOUNT_MAX", "message": "Too high.", "validatorTarget": "fluentValidation", "generatedFragment": "RuleFor(x => x.Amount).LessThanOrEqualTo(1000m).WithErrorCode(\"LEAD_AMOUNT_MAX\").WithMessage(\"Too high.\");" },
            { "id": "LEAD_EMAIL_UNIQ", "entityName": "Lead", "fieldName": "Email", "fieldType": "string", "kind": "unique", "errorCode": "LEAD_EMAIL_DUPLICATE", "message": "Duplicate email.", "validatorTarget": "databaseUnique" },
            { "id": "LEAD_AMOUNT_MIN", "featureId": "CRM.LEADS.ASSIGN", "entityName": "Lead", "fieldName": "Amount", "fieldType": "decimal", "kind": "minimum", "operand": 0, "errorCode": "LEAD_AMOUNT_MIN", "message": "Non-negative.", "validatorTarget": "fluentValidation", "generatedFragment": "RuleFor(x => x.Amount).GreaterThanOrEqualTo(0m).WithErrorCode(\"LEAD_AMOUNT_MIN\").WithMessage(\"Non-negative.\");" }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(irJson);
        var first = BusinessValidationEmitter.EmitFromIr(doc.RootElement, ["src/App.Application/Validation/BusinessValidation.g.cs"]);
        var second = BusinessValidationEmitter.EmitFromIr(doc.RootElement, ["src/App.Application/Validation/BusinessValidation.g.cs"]);

        first.Source.Should().Be(second.Source);
        first.RequiresFluentValidation.Should().BeTrue();
        first.ImplementedRuleIds.Should().BeEquivalentTo(["LEAD_AMOUNT_MAX", "LEAD_EMAIL_FMT", "LEAD_NAME_REQ"]);
        first.DatabaseConstraintRuleIds.Should().BeEquivalentTo(["LEAD_EMAIL_UNIQ"]);
        first.UnresolvedRuleIds.Should().BeEquivalentTo(["LEAD_AMOUNT_MIN"]);
        first.StoredActionValidators.Should().ContainSingle(v => v.Method == "ValidateAssignLead" && v.RuleIds.SequenceEqual(new[] { "LEAD_AMOUNT_MIN" }));
        first.Source.Should().Contain("public static class BusinessValidation");
        first.Source.Should().Contain("public static class StoredBusinessActionValidation");
    }

    [Fact]
    public void BusinessValidationEmitter_FailsOnMissingTypeBindingOrDuplicatePlannedOutput()
    {
        using var missingDoc = JsonDocument.Parse("""
        {
          "projectId": "crm",
          "entities": [],
          "features": [],
          "rules": [
            { "id": "R1", "entityName": "MissingEntity", "fieldName": "Name", "fieldType": "string", "kind": "required", "errorCode": "E1", "message": "Err" }
          ]
        }
        """);
        Assert.Throws<InvalidDataException>(() => BusinessValidationEmitter.EmitFromIr(missingDoc.RootElement))
            .Message.Should().Contain("MISSING_TYPE_BINDING");

        using var validDoc = JsonDocument.Parse("""{"projectId":"crm","entities":[],"features":[],"rules":[]}""");
        Assert.Throws<InvalidOperationException>(() => BusinessValidationEmitter.EmitFromIr(
                validDoc.RootElement,
                ["src/App.Application/Validation/BusinessValidation.g.cs", "src/App.Application/Validation/BusinessValidation.g.cs"]))
            .Message.Should().Contain("DUPLICATE_PLANNED_OUTPUT");
    }
}
