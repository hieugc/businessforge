"""AR-01/AR-02: explicit, deterministic profile and project plan preview."""
import hashlib
import json
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path
from xml.sax.saxutils import quoteattr

ROOT = Path(__file__).resolve().parents[2]
GEN = ROOT / "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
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
        fixture = Path(__file__).parent / "fixtures/default-generation-plan-digests.json"
        self.assertEqual({item["plan"]["projectId"]: item["digest"] for item in plans},
                         json.loads(fixture.read_text(encoding="utf-8")))
        self.assertEqual({p["plan"]["projectId"] for p in plans}, {"crm", "hrm", "inventory"})
        lock = (ROOT / "business/architecture/toolchain.lock").read_text().strip()
        sdk = json.loads((ROOT / "global.json").read_text())["sdk"]["version"]
        for preview in plans:
            plan = preview["plan"]
            self.assertEqual(plan["toolchainDigest"], hashlib.sha256(lock.encode()).hexdigest())
            self.assertEqual(plan["steps"][0]["adapterVersion"], sdk)
            self.assertEqual({project["templateVersion"] for project in plan["projects"]
                              if project["projectKind"] in ("Library", "Web")}, {sdk})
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
            self.assertEqual(preview["digest"], hashlib.sha256(preview["canonicalJson"].encode()).hexdigest())
            self.assertEqual(json.loads(preview["canonicalJson"]), plan)
            self.assertTrue(all(output["stableBusinessId"] == plan["projectId"] for output in plan["outputs"]))
            projects = {project["projectId"]: project for project in plan["projects"]}
            self.assertEqual(projects["Web"]["templateId"], "web")
            self.assertIsNone(projects["Tests"]["templateId"])
            db = next(step for step in plan["steps"] if step["id"] == "database")
            self.assertIn({"kind": "SeedFixture", "reference": plan["projectId"], "required": False}, db["inputRefs"])
            self.assertIn({"kind": "CanonicalIr", "reference": "manifestDigest", "required": True}, db["inputRefs"])
            targets = plan["compilerTargets"]
            self.assertEqual([(target["targetId"], target["commandId"], target["workingDirectory"], target["dependsOn"])
                              for target in targets],
                             [("backendBuild", "dotnet.build-solution", ".", []),
                              ("frontendRestore", "npm.ci", "frontend", ["backendBuild"]),
                              ("frontendBuild", "npm.run-build", "frontend", ["frontendRestore"])])
            self.assertTrue(all(target["configuration"] == "Release" and target["enabledWhen"] == "Verify"
                                for target in targets))
            self.assertEqual(plan["diagnostics"][0]["code"], "PLAN_TESTS_NOT_EXECUTABLE")
            self.assertEqual(plan["diagnostics"][0]["severity"], "Warning")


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

    def test_unordered_contracts_sort_but_ordered_steps_change_plan_receipt(self):
        manifest = json.loads((ROOT / "business/projects/crm.json").read_text())
        with tempfile.TemporaryDirectory(prefix="bf-plan-order-") as tmp:
            directory = Path(tmp)
            data = directory / "crm.json"

            def plan():
                data.write_text(json.dumps(manifest), encoding="utf-8")
                result = invoke(PROFILE, directory)
                self.assertEqual(result.returncode, 0, result.stderr)
                return json.loads(result.stdout)[0]

            baseline = plan()
            manifest["entities"].reverse()
            for entity in manifest["entities"]:
                entity["fields"].reverse()
            manifest["features"].reverse()
            reordered = plan()
            self.assertEqual(reordered["digest"], baseline["digest"])
            assign = next(feature for feature in manifest["features"] if feature["id"] == "CRM.LEADS.ASSIGN")
            assign["steps"][-2:] = reversed(assign["steps"][-2:])
            changed = plan()
            self.assertNotEqual(changed["plan"]["manifestDigest"], baseline["plan"]["manifestDigest"])
            self.assertNotEqual(changed["digest"], baseline["digest"])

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
            diagnostic = json.loads(result.stderr.split(": ", 1)[1])
            self.assertEqual(diagnostic["code"], "PLAN_UNSUPPORTED_PROFILE")
            self.assertEqual(diagnostic["severity"], "Error")
            self.assertTrue(diagnostic["remediation"])

    def test_pure_plan_validator_fails_closed_before_execution(self):
        # Compile actual ModelGen as a friend assembly; copied compiler code and
        # stubbed IR drift when a new emitter becomes part of the generation plan.
        with tempfile.TemporaryDirectory(prefix="bf-plan-validate-") as tmp:
            cwd = Path(tmp)
            (cwd / "Check.csproj").write_text(f"""
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <AssemblyName>BusinessForge.ControlApi.Tests</AssemblyName>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include={quoteattr(str(GEN))} />
  </ItemGroup>
</Project>
""", encoding="utf-8")
            shutil.copyfile(ROOT / "global.json", cwd / "global.json")
            (cwd / "Program.cs").write_text(VALIDATOR_HARNESS, encoding="utf-8")
            result = subprocess.run(["dotnet", "run", "--configuration", "Release", "--",
                                     str(ROOT / "business/projects"),
                                     str(ROOT / "business/schema/project-manifest-v1.schema.json")],
                                    cwd=cwd, capture_output=True, text=True, timeout=90)
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            self.assertIn("validated 7 malformed plans", result.stdout)


VALIDATOR_HARNESS = """
using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.IR;
var profile = new ArchitectureProfile("1.0", "modular-monolith-clean-ddd-vslice", "1.0.0",
    "ModularMonolith", "CleanArchitecture", "DDDTactical", "VerticalSlice", "MinimalApi", "ReactSPA",
    "EFCorePostgreSQL", ["REST"], ["backend", "database", "frontend", "models", "tests"]);
var manifests = await new ManifestCompiler().CompileAsync(args[0], args[1]);
var snapshot = manifests.Snapshots.Single(item => item.Ir.ProjectId == "crm");
var plan = GenerationPlanCompiler.Compile(snapshot, profile).Plan;

void Reject(string code, GenerationPlan corrupted)
{
    try { GenerationPlanCompiler.Validate(corrupted); }
    catch (PlanValidationException error) when (error.Diagnostic.Code == code && error.Diagnostic.Severity == "Error")
    { return; }
    throw new InvalidOperationException("Expected " + code);
}

Reject("PLAN_PROJECT_CYCLE", plan with { ProjectReferences =
    [..plan.ProjectReferences, new("Domain", "Application", "ProjectReference")] });
Reject("PLAN_REFERENCE_DIRECTION", plan with { ProjectReferences =
    [..plan.ProjectReferences, new("Frontend", "Domain", "ProjectReference")] });
Reject("PLAN_OUTPUT_OWNERSHIP", plan with { Outputs =
    [..plan.Outputs, plan.Outputs[0] with { RelativePath = "app.slnx" }] });
Reject("PLAN_OUTPUT_OWNERSHIP", plan with { Outputs =
    [..plan.Outputs, plan.Outputs[0] with { RelativePath = "../bad.txt" }] });
Reject("PLAN_INPUT_REFERENCE", plan with { Steps =
    [plan.Steps[0] with { InputRefs = [new("Artifact", "reports/runtime-capabilities.json")] }, ..plan.Steps.Skip(1)] });
Reject("PLAN_STEP_CYCLE", plan with { Steps =
    [plan.Steps[0] with { DependsOn = ["verify"] }, ..plan.Steps.Skip(1)] });
Reject("PLAN_COMPILER_TARGET", plan with { CompilerTargets =
    [plan.CompilerTargets[0] with { WorkingDirectory = "../elsewhere" }, ..plan.CompilerTargets.Skip(1)] });
Console.WriteLine("validated 7 malformed plans");

"""


if __name__ == "__main__":
    unittest.main()
