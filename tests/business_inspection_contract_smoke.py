"""V-03/T-01: declared graph and business example simulation contracts."""
import json
import subprocess
import unittest
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]

class BusinessInspectionContracts(unittest.TestCase):
    def test_declared_graph_and_numeric_examples(self):
        result = subprocess.run(["dotnet", "run", "--no-build", "--configuration", "Release",
            "--project", str(ROOT / "tools/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"),
            "--", "--input", str(ROOT / "business/projects"),
            "--schema", str(ROOT / "business/schema/project-manifest-v1.schema.json"),
            "--validate-only", "true", "--inspection-preview", "true"],
            cwd=ROOT, text=True, capture_output=True, timeout=60)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        reports = json.loads(result.stdout)
        self.assertEqual({r["projectId"] for r in reports}, {"crm", "hrm", "inventory"})
        for report in reports:
            nodes = {n["id"] for n in report["nodes"]}
            self.assertEqual(len(nodes), len(report["nodes"]))
            self.assertTrue(all(n.startswith(report["projectId"] + ":") for n in nodes))
            self.assertTrue(all(e["from"] in nodes and e["to"] in nodes for e in report["edges"]))
            self.assertTrue(all(e["evidence"] == "declared" for e in report["edges"]))
            self.assertTrue(report["partial"])
        crm = next(r for r in reports if r["projectId"] == "crm")
        assign = next(n for n in crm["nodes"] if n["stableId"] == "CRM.LEADS.ASSIGN")
        self.assertTrue(any(e["from"] == assign["id"] and e["kind"] == "step" for e in crm["edges"]))
        cases = [c for c in crm["scenarios"] if c["ruleId"] == "LEAD_AMOUNT_MIN"]
        self.assertEqual([c["actualValid"] for c in cases], [False, True])
        self.assertTrue(all(c["status"] == "Passed" for c in cases))
        self.assertTrue(any(c["ruleId"] == "CONTACT_EMAIL_DOMAIN" and c["status"] == "Unsupported" for c in crm["scenarios"]))

if __name__ == "__main__":
    unittest.main()
