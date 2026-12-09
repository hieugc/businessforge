"""Unit tests verifying V-01/V-03, T-02/T-04/T-06, and C-02/C-04/C-06 dotnet tool harnesses."""

import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class DotnetToolsVerificationTests(unittest.TestCase):
    _built_projects: set[str] = set()

    def _run_tool(self, project_rel: str, *tool_args: str) -> subprocess.CompletedProcess[str]:
        if project_rel not in self._built_projects:
            build = subprocess.run(
                ["dotnet", "build", str(ROOT / project_rel), "--configuration", "Release", "-nodeReuse:false"],
                cwd=ROOT,
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(build.returncode, 0, f"Build failed for {project_rel}:\n{build.stdout}\n{build.stderr}")
            self._built_projects.add(project_rel)
        return subprocess.run(
            ["dotnet", "run", "--project", str(ROOT / project_rel), "--configuration", "Release", "--no-build", "--", *tool_args],
            cwd=ROOT,
            capture_output=True,
            text=True,
            check=False,
        )

    def _run_tool_verify(self, project_rel: str, expected_text: str) -> None:
        proc = self._run_tool(project_rel, "--verify")
        self.assertEqual(proc.returncode, 0, f"{project_rel} failed:\nSTDOUT:\n{proc.stdout}\nSTDERR:\n{proc.stderr}")
        self.assertIn(expected_text, proc.stdout)

    def test_symbol_index_v01_v03(self) -> None:
        proj = "tools/BusinessForge.SymbolIndex/BusinessForge.SymbolIndex.csproj"
        self._run_tool_verify(proj, "V-01/V-03 verification passed")
        real_idx = self._run_tool(proj, "index", str(ROOT), "BusinessForge.slnx", "businessforge")
        self.assertEqual(real_idx.returncode, 0, real_idx.stderr)
        payload = json.loads(real_idx.stdout)
        self.assertGreater(payload["symbolCount"], 20)
        self.assertGreater(payload["generatedCount"], 0)
        self.assertGreater(payload["customCount"], 0)

        crm_graph = self._run_tool(proj, "graph", str(ROOT), "BusinessForge.slnx", "business/projects/crm.json", "CRM.LEADS.ASSIGN")
        self.assertEqual(crm_graph.returncode, 0, crm_graph.stderr)
        crm_payload = json.loads(crm_graph.stdout)
        self.assertGreater(crm_payload["nodeCount"], 0)
        self.assertGreater(crm_payload["edgeCount"], 0)
        self.assertGreater(crm_payload["sliceEdgeCount"], 0)

        hrm_graph = self._run_tool(proj, "graph", str(ROOT), "BusinessForge.slnx", "business/projects/hrm.json")
        self.assertEqual(hrm_graph.returncode, 0, hrm_graph.stderr)
        hrm_payload = json.loads(hrm_graph.stdout)
        self.assertGreater(hrm_payload["nodeCount"], 0)

    def test_testgen_t02_t04_t06(self) -> None:
        proj = "tools/BusinessForge.TestGen/BusinessForge.TestGen.csproj"
        self._run_tool_verify(proj, "T-02/T-04/T-06 verification passed")

        for domain in ("crm", "hrm", "inventory"):
            manifest = str(ROOT / f"business/projects/{domain}.json")
            digests: dict[str, str] = {}
            for fw in ("xunit", "nunit"):
                first = self._run_tool(proj, "emit-domain", manifest, "--framework", fw)
                second = self._run_tool(proj, "emit-domain", manifest, "--framework", fw)
                self.assertEqual(first.returncode, 0, first.stderr)
                self.assertEqual(second.returncode, 0, second.stderr)
                p1 = json.loads(first.stdout)
                p2 = json.loads(second.stdout)
                self.assertGreater(p1["mappingsCount"], 0)
                self.assertEqual(p1["framework"], fw)
                self.assertEqual(p1["Sha256"], p2["Sha256"])
                digests[fw] = p1["Sha256"]
            self.assertNotEqual(digests["xunit"], digests["nunit"])

            regen = self._run_tool(proj, "verify-regen", manifest)
            self.assertEqual(regen.returncode, 0, regen.stderr)
            regen_payload = json.loads(regen.stdout)
            self.assertTrue(regen_payload["passed"])
            self.assertEqual(regen_payload["violationsCount"], 0)
            self.assertEqual(len(regen_payload["domainSha256"]), 64)

            journeys = self._run_tool(proj, "emit-journeys", manifest)
            self.assertEqual(journeys.returncode, 0, journeys.stderr)
            j_payload = json.loads(journeys.stdout)
            self.assertEqual(j_payload["project"], domain)
            self.assertGreaterEqual(j_payload["journeyCount"], 2)
            self.assertTrue(j_payload["isolatedVerified"])

    def test_cli_c02_c06(self) -> None:
        proj = "tools/BusinessForge.Cli/BusinessForge.Cli.csproj"
        self._run_tool_verify(proj, "C-02/C-06 verification passed")

        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            output_root = tmp_path / "apps"
            plan_root = tmp_path / "plans"
            custom_file = output_root / "crm" / "Custom" / "LeadExtension.cs"
            custom_file.parent.mkdir(parents=True, exist_ok=True)
            custom_file.write_text("// initial custom", encoding="utf-8")

            manifest = str(ROOT / "business/projects/crm.json")
            diff1 = self._run_tool(proj, "diff", "crm", manifest, str(output_root), str(plan_root))
            self.assertEqual(diff1.returncode, 0, diff1.stderr)
            d1 = json.loads(diff1.stdout)
            self.assertEqual(d1["projectId"], "crm")
            self.assertGreater(len(d1["entries"]), 0)
            self.assertEqual(custom_file.read_text(encoding="utf-8"), "// initial custom")

            # Drift custom file between diff and apply -> conflict with zero partial write
            custom_file.write_text("// drifted custom", encoding="utf-8")
            conflict = self._run_tool(proj, "apply", str(plan_root), d1["changeSetId"], d1["baseDigest"], "idem-1")
            self.assertEqual(conflict.returncode, 2, conflict.stdout + conflict.stderr)
            c_payload = json.loads(conflict.stdout)
            self.assertEqual(c_payload["status"], "Conflict")
            self.assertGreater(len(c_payload["conflicts"]), 0)
            self.assertFalse((output_root / "crm" / "Generated").exists())

            # Fresh diff -> apply -> idempotent replay
            diff2 = self._run_tool(proj, "diff", "crm", manifest, str(output_root), str(plan_root))
            self.assertEqual(diff2.returncode, 0, diff2.stderr)
            d2 = json.loads(diff2.stdout)

            applied = self._run_tool(proj, "apply", str(plan_root), d2["changeSetId"], d2["baseDigest"], "idem-2")
            self.assertEqual(applied.returncode, 0, applied.stdout + applied.stderr)
            self.assertEqual(json.loads(applied.stdout)["status"], "Applied")
            self.assertTrue((output_root / "crm" / "Generated" / "CrmManifest.g.cs").is_file())
            self.assertEqual(custom_file.read_text(encoding="utf-8"), "// drifted custom")

            replay = self._run_tool(proj, "apply", str(plan_root), d2["changeSetId"], d2["baseDigest"], "idem-2")
            self.assertEqual(replay.returncode, 0, replay.stdout + replay.stderr)
            self.assertEqual(json.loads(replay.stdout)["status"], "AlreadyApplied")

        matrix = self._run_tool(proj, "matrix", str(ROOT))
        self.assertEqual(matrix.returncode, 2, matrix.stderr)
        payload = json.loads(matrix.stdout)
        self.assertFalse(payload["EligibleToRelease"])
        self.assertEqual(sorted(r["Project"] for r in payload["Rows"]), ["crm", "hrm", "inventory"])
        for row in payload["Rows"]:
            self.assertEqual(row["Verdicts"], {
                "manifestValid": 0, "diffApply": 0, "releaseBuild": 2,
                "architecture": 2, "businessTests": 2, "crudJourney": 2,
            })

    def test_apphost_c04(self) -> None:
        self._run_tool_verify("tools/BusinessForge.AppHost/BusinessForge.AppHost.csproj", "C-04 verification passed")


if __name__ == "__main__":
    unittest.main()
