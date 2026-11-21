"""B-07 field, database and business validation contracts."""
import copy
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GENERATOR = ROOT / "tools" / "BusinessForge.ModelGen" / "BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business" / "schema" / "project-manifest-v1.schema.json"
CRM = ROOT / "business" / "projects" / "crm.json"


def rule_manifest():
    return json.loads(CRM.read_text(encoding="utf-8"))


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

    def test_amount_minimum_has_stable_error_code_and_fluent_validation_target(self):
        code, output = self.invoke(rule_manifest())
        self.assertEqual(code, 0, output)
        self.assertIn('"id":"LEAD_AMOUNT_MIN"', output)
        self.assertIn('"errorCode":"AMOUNT_MIN"', output)
        self.assertIn('"kind":"minimum"', output)
        self.assertIn('"validatorTarget":"fluentValidation"', output)
        self.assertIn('GreaterThanOrEqualTo(0m)', output)
        self.assertIn('"id":"Lead_Amount_REQUIRED"', output)
        self.assertIn('NotNull()', output)
        self.assertNotIn('RuleFor(x => x.Amount).NotEmpty()', output)

    def test_unique_email_maps_to_database_unique_constraint(self):
        code, output = self.invoke(rule_manifest())
        self.assertEqual(code, 0, output)
        self.assertIn('"id":"CONTACT_EMAIL_UNIQUE"', output)
        self.assertIn('"constraintName":"UX_Contact_Email"', output)
        self.assertIn('"validatorTarget":"databaseUnique"', output)
        self.assertIn('HasDatabaseName(\\\"UX_Contact_Email\\\")', output)

    def test_async_custom_rule_requires_fixture_id(self):
        data = rule_manifest()
        data["rules"][1].pop("fixtureId")
        code, output = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("async custom rule requires fixtureId", output)

    def test_async_custom_rule_exposes_fixture_requirement(self):
        code, output = self.invoke(rule_manifest())
        self.assertEqual(code, 0, output)
        self.assertIn('"isAsync":true', output)
        self.assertIn('"fixtureId":"contact-email-domain-fixture"', output)
        self.assertIn('"requiresFixture":true', output)
        self.assertIn('MustAsync', output)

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
