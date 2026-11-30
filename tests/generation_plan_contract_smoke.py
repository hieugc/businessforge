"""AR-01/AR-02: explicit, deterministic profile and project plan preview."""
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GEN = ROOT / "tools/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
PROFILE = ROOT / "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json"

def reverse_object_keys(value):
    if isinstance(value, dict):
        return {key: reverse_object_keys(value[key]) for key in reversed(list(value))}
    if isinstance(value, list):
        return [reverse_object_keys(item) for item in value]
    return value


def invoke(profile, input_dir=ROOT / "business/projects"):
    return subprocess.run(["dotnet", "run", "--no-build", "--configuration", "Release",
        "--project", str(GEN), "--", "--input", str(input_dir),
        "--schema", str(ROOT / "business/schema/project-manifest-v1.schema.json"),
        "--validate-only", "true", "--plan-preview", str(profile)],
        cwd=ROOT, capture_output=True, text=True, timeout=60)

class GenerationPlanContracts(unittest.TestCase):
    def test_same_input_produces_same_plan_and_reference_graph(self):
        first, second = invoke(PROFILE), invoke(PROFILE)
        self.assertEqual(first.returncode, 0, first.stdout + first.stderr)
        self.assertEqual(second.returncode, 0, second.stdout + second.stderr)
        self.assertEqual(first.stdout, second.stdout)
        plans = json.loads(first.stdout)
        self.assertEqual({p["plan"]["projectId"] for p in plans}, {"crm", "hrm", "inventory"})
        for preview in plans:
            plan = preview["plan"]
            self.assertEqual(plan["profileVersion"], "1.0.0")
            self.assertTrue(all(step["implemented"] for step in plan["steps"]))
            self.assertEqual([step["id"] for step in plan["steps"]],
                             ["scaffold", "models", "database", "backend", "frontend", "inspection", "verify"])
            declared = {output["relativePath"]: output for output in plan["outputs"]}
            for step in plan["steps"]:
                self.assertTrue(all(declared[path]["required"] for path in step["outputRefs"]))
            refs = {(r["fromProject"], r["toProject"]) for r in plan["projectReferences"]}
            self.assertEqual(refs, {("Application", "Domain"), ("Infrastructure", "Domain"),
                                    ("Infrastructure", "Application"), ("Web", "Application"),
                                    ("Web", "Infrastructure")})
            seen = set()
            for step in plan["steps"]:
                self.assertLessEqual(set(step["dependsOn"]), seen)
                seen.add(step["id"])
            paths = [o["relativePath"] for o in plan["outputs"]]
            self.assertEqual(len(paths), len(set(paths)))
            self.assertTrue(all(not Path(p).is_absolute() and ".." not in Path(p).parts for p in paths))
            self.assertEqual(len(preview["digest"]), 64)

    def test_plan_digest_is_invariant_to_manifest_object_key_order(self):
        manifest = json.loads((ROOT / "business/projects/crm.json").read_text())
        with tempfile.TemporaryDirectory(prefix="bf-plan-canonical-") as tmp:
            first_dir, second_dir = Path(tmp) / "first", Path(tmp) / "second"
            first_dir.mkdir()
            second_dir.mkdir()
            (first_dir / "crm.json").write_text(json.dumps(manifest), encoding="utf-8")
            (second_dir / "crm.json").write_text(
                json.dumps(reverse_object_keys(manifest)), encoding="utf-8"
            )

            first = invoke(PROFILE, first_dir)
            second = invoke(PROFILE, second_dir)
            self.assertEqual(first.returncode, 0, first.stdout + first.stderr)
            self.assertEqual(second.returncode, 0, second.stdout + second.stderr)
            first_preview = json.loads(first.stdout)[0]
            second_preview = json.loads(second.stdout)[0]
            self.assertEqual(first_preview["digest"], second_preview["digest"])
            self.assertEqual(first_preview["canonicalJson"], second_preview["canonicalJson"])
            for key in ("manifestDigest", "profileDigest", "toolchainDigest"):
                self.assertEqual(len(first_preview["plan"][key]), 64)

    def test_unknown_profile_is_not_silently_substituted(self):
        import tempfile
        with tempfile.TemporaryDirectory() as tmp:
            bad = Path(tmp) / "profile.json"
            profile = json.loads(PROFILE.read_text())
            profile["deploymentTopology"] = "Microservices"
            bad.write_text(json.dumps(profile))
            result = invoke(bad)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Unsupported architecture profile", result.stdout + result.stderr)

if __name__ == "__main__":
    unittest.main()
