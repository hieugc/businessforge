import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import planned_output


class PlannedOutputTests(unittest.TestCase):
    def test_resolves_database_outputs_from_plan_not_adapter_constants(self):
        plan = {
            "outputs": [
                {"generatorId": "database", "relativePath": "custom/infra/CrmDbContext.g.cs", "required": True},
                {"generatorId": "database", "relativePath": "custom/infra/SeedFixtureApplier.g.cs", "required": True},
                {"generatorId": "database", "relativePath": "custom/infra/SeedFixtures/seed-fixtures.json", "required": True},
                {"generatorId": "database", "relativePath": "custom/reports/seed-fixtures.json", "required": True},
                {"generatorId": "database", "relativePath": "custom/reports/reference-seeds.json", "required": True},
            ]
        }

        self.assertEqual(
            planned_output(plan, "database", "CrmDbContext.g.cs"),
            "custom/infra/CrmDbContext.g.cs",
        )
        self.assertEqual(
            planned_output(plan, "database", "SeedFixtureApplier.g.cs"),
            "custom/infra/SeedFixtureApplier.g.cs",
        )
        self.assertEqual(
            planned_output(plan, "database", "SeedFixtures/seed-fixtures.json"),
            "custom/infra/SeedFixtures/seed-fixtures.json",
        )
        self.assertEqual(
            planned_output(plan, "database", "reports/seed-fixtures.json"),
            "custom/reports/seed-fixtures.json",
        )

    def test_rejects_missing_or_ambiguous_planned_output(self):
        with self.assertRaisesRegex(ValueError, "Missing planned output"):
            planned_output({"outputs": []}, "database", "CrmDbContext.g.cs")

        with self.assertRaisesRegex(ValueError, "Ambiguous planned output"):
            planned_output(
                {
                    "outputs": [
                        {"generatorId": "database", "relativePath": "a/CrmDbContext.g.cs", "required": True},
                        {"generatorId": "database", "relativePath": "b/CrmDbContext.g.cs", "required": True},
                    ]
                },
                "database",
                "CrmDbContext.g.cs",
            )

    def test_ignores_optional_outputs_when_resolving_required_artifacts(self):
        plan = {
            "outputs": [
                {"generatorId": "database", "relativePath": "optional/CrmDbContext.g.cs", "required": False},
                {"generatorId": "database", "relativePath": "required/CrmDbContext.g.cs", "required": True},
            ]
        }
        self.assertEqual(
            planned_output(plan, "database", "CrmDbContext.g.cs"),
            "required/CrmDbContext.g.cs",
        )


if __name__ == "__main__":
    unittest.main()
