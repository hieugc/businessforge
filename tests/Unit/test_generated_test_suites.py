import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

import generate_test_suites as gen  # noqa: E402


class GeneratedTestSuitesTests(unittest.TestCase):
    def test_t02_t04_t06_emit_deterministic_tests_from_crm_manifest(self):
        crm = json.loads((ROOT / "business/projects/crm.json").read_text(encoding="utf-8"))
        digests_1 = gen.verify_regeneration_determinism(crm)
        digests_2 = gen.verify_regeneration_determinism(crm)
        self.assertEqual(digests_1, digests_2)

        domain_cs = gen.emit_domain_tests(crm)
        self.assertIn("Rule_LeadAmountMin_Enforces_Minimum_On_Lead", domain_cs)
        self.assertIn("Assert.Equal(false, (-1m >= bound));", domain_cs)
        self.assertIn("Workflow_CrmLeadsLifecycle_Enforces_Terminal_And_Valid_Transitions", domain_cs)

        journey_js = gen.emit_playwright_journeys(crm)
        self.assertIn("CRM.LEADS.ASSIGN", journey_js)
        self.assertIn('allowedRoles: ["Editor"]', journey_js)


if __name__ == "__main__":
    unittest.main()
