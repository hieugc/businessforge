"""BE-01 scaffold safety without installing any template dependencies."""
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import scaffold_preflight as probe


class ScaffoldPreflightTests(unittest.TestCase):
    def test_wrapper_refuses_existing_custom_root_without_running_dotnet(self):
        with tempfile.TemporaryDirectory() as name:
            root = Path(name)
            (root / "scripts").mkdir()
            script = root / "scripts/new-generated-app.sh"
            shutil.copyfile(ROOT / "scripts/new-generated-app.sh", script)
            (root / "business/projects").mkdir(parents=True)
            (root / "business/projects/crm.json").write_text("{}")
            (root / "generated-apps/crm").mkdir(parents=True)
            custom = root / "generated-apps/crm/custom.cs"
            custom.write_text("keep me")
            for mode in ("--preflight", "--businessforge-starter"):
                result = subprocess.run(["bash", str(script), "crm", mode], capture_output=True, text=True)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn("Refusing to overwrite", result.stderr)
                self.assertEqual(custom.read_text(), "keep me")
            self.assertEqual(list(custom.parent.iterdir()), [custom])

    def test_archive_pins_hash_and_rejects_post_actions(self):
        policy = {"template": {"license": "MIT"}}
        with tempfile.TemporaryDirectory() as name:
            archive = Path(name) / "scope.nupkg"
            with zipfile.ZipFile(archive, "w") as z:
                z.writestr(probe.NAME + ".nuspec",
                           f"<package><metadata><id>{probe.NAME}</id><version>{probe.VERSION}</version>"
                           "<license>MIT</license></metadata></package>")
                z.writestr("content/.template.config/template.json", json.dumps({"postActions": [{"unsafe": True}]}))
            with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
                probe.archive_proof(archive, policy)
            digest = hashlib.sha256(archive.read_bytes()).hexdigest()
            with patch.object(probe, "SHA256", digest):
                with self.assertRaisesRegex(ValueError, "post-actions"):
                    probe.archive_proof(archive, policy)

    def test_report_reads_real_reference_version_and_rejects_accidental_restore(self):
        policy = json.loads(probe.POLICY.read_text())
        with tempfile.TemporaryDirectory() as name:
            root = Path(name)
            (root / "Directory.Packages.props").write_text(
                '<Project><ItemGroup><PackageVersion Include="AutoMapper" Version="16.1.1"/></ItemGroup></Project>')
            (root / "App.csproj").write_text('<Project><ItemGroup><PackageReference Include="AutoMapper"/></ItemGroup></Project>')
            result = probe.inspect_tree(root, policy)
            self.assertEqual(result["blockedDependencies"][0]["version"], "16.1.1")
            self.assertEqual(result["projects"], ["App.csproj"])
            (root / "App" / "obj").mkdir(parents=True)
            (root / "App" / "obj" / "project.assets.json").write_text("{}")
            with self.assertRaisesRegex(ValueError, "unexpectedly performed"):
                probe.inspect_tree(root, policy)


if __name__ == "__main__":
    unittest.main()
