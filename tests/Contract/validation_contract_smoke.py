"""B-07 field, database and business validation contracts."""
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GENERATOR = ROOT / "src" / "BusinessForge.ModelGen" / "BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business" / "schema" / "project-manifest-v1.schema.json"
CRM = ROOT / "business" / "projects" / "crm.json"


def rule_manifest():
    return json.loads(CRM.read_text(encoding="utf-8"))


def preview_by_id(output):
    return {rule["id"]: rule for rule in json.loads(output)}


class ValidationContracts(unittest.TestCase):
    def invoke(self, data):
        with tempfile.TemporaryDirectory(prefix="bf-validation-contract-") as temp:
            root = Path(temp)
            source = root / "manifests"
            source.mkdir()
            (source / "crm.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
            command = [
                "dotnet", "run", "--no-build", "--configuration", "Release",
                "--project", str(GENERATOR), "--",
                "--input", str(source), "--schema", str(SCHEMA),
                "--validate-only", "true", "--rules-preview", "true",
            ]
            result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
            return result.returncode, result.stdout + result.stderr

    def test_amount_minimum_has_stable_error_code_and_accepts_zero(self):
        code, output = self.invoke(rule_manifest())
        self.assertEqual(code, 0, output)
        rules = preview_by_id(output)
        amount_min = rules["LEAD_AMOUNT_MIN"]
        self.assertEqual(amount_min["errorCode"], "AMOUNT_MIN")
        self.assertEqual(amount_min["kind"], "minimum")
        self.assertEqual(amount_min["validatorTarget"], "fluentValidation")
        self.assertIn("GreaterThanOrEqualTo(0m)", amount_min["generatedFragment"])

        # Required on a numeric property must check presence/nullability, not reject zero.
        amount_required = rules["Lead_Amount_REQUIRED"]
        self.assertIn("NotNull()", amount_required["generatedFragment"])
        self.assertNotIn(".NotEmpty()", amount_required["generatedFragment"])

    def test_unique_email_maps_to_database_unique_constraint(self):
        code, output = self.invoke(rule_manifest())
        self.assertEqual(code, 0, output)
        rules = preview_by_id(output)
        unique = rules["Contact_Email_UNIQUE"]
        self.assertEqual(unique["constraintName"], "UX_Contact_Email")
        self.assertEqual(unique["validatorTarget"], "databaseUnique")
        self.assertIn('HasDatabaseName("UX_Contact_Email")', unique["generatedFragment"])
        self.assertIn(".IsUnique()", unique["generatedFragment"])

    def test_email_rule_emits_fluent_validation_for_canonical_string_field(self):
        data = rule_manifest()
        existing = data["rules"][1]
        data["rules"].append({
            "id": "CONTACT.EMAIL.FORMAT",
            "entityId": "Contact",
            "fieldId": existing["fieldId"],
            "kind": "email",
            "errorCode": "CONTACT_EMAIL_INVALID",
            "message": "Enter a valid contact email",
        })
        code, output = self.invoke(data)
        self.assertEqual(code, 0, output)
        rule = preview_by_id(output)["CONTACT.EMAIL.FORMAT"]
        self.assertEqual(rule["validatorTarget"], "fluentValidation")
        self.assertIn(".EmailAddress()", rule["generatedFragment"])
        self.assertIn("ApplyConditionTo.CurrentValidator", rule["generatedFragment"])
        self.assertIn('WithErrorCode("CONTACT_EMAIL_INVALID")', rule["generatedFragment"])

    def test_email_rule_rejects_non_string_field(self):
        data = rule_manifest()
        data["rules"][0]["kind"] = "email"
        data["rules"][0].pop("operand")
        code, output = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("email validation requires a string field", output)

    def test_async_custom_rule_requires_fixture_id(self):
        data = rule_manifest()
        data["rules"][1].pop("fixtureId")
        code, output = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("async custom rule requires fixtureId", output)

    def test_async_custom_rule_exposes_fixture_and_async_emitter(self):
        code, output = self.invoke(rule_manifest())
        self.assertEqual(code, 0, output)
        rule = preview_by_id(output)["CONTACT_EMAIL_DOMAIN"]
        self.assertTrue(rule["isAsync"])
        self.assertEqual(rule["fixtureId"], "contact-email-domain-fixture")
        self.assertTrue(rule["requiresFixture"])
        self.assertIn("MustAsync", rule["generatedFragment"])

    def test_unknown_rule_field_is_rejected_before_generation(self):
        data = rule_manifest()
        data["rules"][0]["fieldId"] = "missing-field"
        code, output = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Unknown validation field", output)

    def test_rule_preview_is_deterministic_when_rule_order_changes(self):
        data = rule_manifest()
        code_a, output_a = self.invoke(data)
        data["rules"].reverse()
        code_b, output_b = self.invoke(data)
        self.assertEqual(code_a, 0, output_a)
        self.assertEqual(code_b, 0, output_b)
        self.assertEqual(json.loads(output_a), json.loads(output_b))


if __name__ == "__main__":
    unittest.main()
