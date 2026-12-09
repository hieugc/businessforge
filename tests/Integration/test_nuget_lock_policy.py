"""Use real MSBuild/NuGet to verify lock enforcement and standalone app isolation."""
import json
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODELGEN = Path("src/BusinessForge.ModelGen")


def dotnet(*args, cwd):
    return subprocess.run(["dotnet", *args], cwd=cwd, capture_output=True, text=True, timeout=90)


class NugetLockPolicyTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="bf-nuget-lock-")
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name).resolve()
        for path in ("Directory.Build.props", "Directory.Packages.props", "global.json"):
            shutil.copy2(ROOT / path, self.root / path)

    def test_real_locked_restore_rejects_changed_central_pin_without_rewriting_lock(self):
        location = self.root / MODELGEN
        location.mkdir(parents=True)
        name = "BusinessForge.ModelGen.csproj"
        for path in (name, "packages.lock.json"):
            shutil.copy2(ROOT / MODELGEN / path, location / path)
        path = location / "packages.lock.json"
        original = path.read_bytes()
        check = dotnet("restore", str(location / name), "--locked-mode", cwd=self.root)
        self.assertEqual(check.returncode, 0, check.stdout + check.stderr)

        central = self.root / "Directory.Packages.props"
        pins = central.read_text(encoding="utf-8")
        tracked = json.loads(original)["dependencies"]["net10.0"]["NJsonSchema"]["resolved"]
        changed_pin = ".".join(tracked.split(".")[:2]) + ".999"
        old = f'Include="NJsonSchema" Version="{tracked}"'
        self.assertIn(old, pins)
        central.write_text(pins.replace(old, f'Include="NJsonSchema" Version="{changed_pin}"'), encoding="utf-8")
        drift = dotnet("restore", str(location / name), "--locked-mode", cwd=self.root)
        self.assertNotEqual(drift.returncode, 0, drift.stdout + drift.stderr)
        self.assertIn("NU1004", drift.stdout + drift.stderr)
        self.assertEqual(path.read_bytes(), original)

    def test_standalone_projects_keep_explicit_versions_even_if_named_businessforge(self):
        folder = self.root / "generated-apps/sample/src/BusinessForge.Generated"
        folder.mkdir(parents=True)
        project = folder / "BusinessForge.Generated.csproj"
        project.write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework>'
            '</PropertyGroup><ItemGroup><PackageReference Include="NJsonSchema" Version="11.6.1" />'
            '</ItemGroup></Project>', encoding="utf-8")
        result = dotnet("msbuild", str(project),
                        "-getProperty:ManagePackageVersionsCentrally,RestoreLockedMode",
                        "-getItem:PackageVersion,PackageReference", cwd=self.root)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        data = json.loads(result.stdout)
        self.assertNotEqual(data["Properties"]["ManagePackageVersionsCentrally"].lower(), "true")
        self.assertNotEqual(data["Properties"]["RestoreLockedMode"].lower(), "true")
        self.assertEqual(data["Items"]["PackageVersion"], [])
        self.assertEqual(data["Items"]["PackageReference"][0]["Version"], "11.6.1")
