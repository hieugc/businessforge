"""C-01: EF scalar metadata projection from a trusted local export."""
import copy
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLI = ROOT / "scripts/businessforge_cli.py"
SNAPSHOT = {"format": "businessforge.ef-core-scalars/v1", "entities": [{
    "name": "Customer", "primaryKey": ["CustomerNumber"], "unsupportedFacets": [],
    "properties": [
        {"name": "CustomerNumber", "clrType": "System.Int64", "nullable": False},
        {"name": "Phone", "clrType": "System.String", "nullable": True},
    ],
}]}


class EfMetadataTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="bf-ef-import-")
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name).resolve()
        self.checkout = self.root / "checkout"
        subprocess.run(["git", "init", "-q", str(self.checkout)], check=True)
        self.catalog = self.root / "catalog"
        self.metadata = self.checkout / "ef-model.json"
        self.metadata.write_text(json.dumps(SNAPSHOT))

    def cli(self, *args, source="ef-model.json", expected=0):
        result = subprocess.run(
            [sys.executable, str(CLI), "projects", "import", str(self.checkout), "--slug", "imported",
             "--root", str(self.catalog), "--ef-metadata-relative", source, *args],
            capture_output=True, text=True, check=False)
        self.assertEqual(result.returncode, expected, result.stderr)
        return json.loads(result.stdout) if expected == 0 else result.stderr

    def test_preview_and_apply_use_exported_nonconventional_key(self):
        original = self.metadata.read_bytes()
        custom = self.checkout / "CustomerDbContext.cs"
        custom.write_text("// Retain custom source exactly")
        preview = self.cli()
        self.assertEqual(preview["status"], "MetadataPreview")
        self.assertFalse(self.catalog.exists())
        fields = preview["manifest"]["entities"][0]
        self.assertEqual(fields["primaryKey"], "CustomerNumber")
        self.assertEqual(fields["fields"][1], {"name": "Phone", "type": "string", "required": False})
        self.assertEqual(preview["provenance"][0]["primaryKeyPointer"], "/entities/0/primaryKey/0")
        self.assertEqual(preview["manifest"]["relationships"], [])
        self.assertEqual(self.cli("--apply-sha256", preview["reviewSha256"])["status"], "Imported")
        self.assertEqual(json.loads((self.catalog / "imported.json").read_text()), preview["manifest"])
        self.assertEqual(self.metadata.read_bytes(), original)
        self.assertEqual(custom.read_text(), "// Retain custom source exactly")
        self.assertIn("already exists", self.cli("--apply-sha256", preview["reviewSha256"], expected=1))

    def test_unsupported_entity_fails_before_catalog_write(self):
        for change in ({"primaryKey": ["CustomerNumber", "Phone"]}, {"primaryKey": ["Phone"]},
                       {"unsupportedFacets": ["foreignKeys"]}, {"properties": [
                           {"name": "CustomerNumber", "clrType": "Custom.Key", "nullable": False}
                       ]}):
            with self.subTest(change=change):
                self.metadata.write_text(json.dumps({**SNAPSHOT, "entities": [{**SNAPSHOT["entities"][0], **change}]}))
                preview = self.cli()
                self.assertEqual(preview["status"], "NoSupportedEntities")
                self.assertTrue(preview["unmapped"])
                self.assertIn("No supported entity", self.cli("--apply-sha256", preview["reviewSha256"], expected=1))
                self.assertFalse(self.catalog.exists())

    def test_duplicate_names_and_json_members_are_rejected(self):
        snapshot = copy.deepcopy(SNAPSHOT)
        snapshot["entities"].append(snapshot["entities"][0])
        self.metadata.write_text(json.dumps(snapshot))
        self.assertEqual(self.cli()["status"], "NoSupportedEntities")
        self.metadata.write_text('{"format":"x","format":"businessforge.ef-core-scalars/v1","entities":[]}')
        self.assertIn("duplicate JSON", self.cli(expected=1))

    def test_drift_and_path_escape_fail(self):
        before = self.cli()["reviewSha256"]
        self.metadata.write_text(json.dumps(SNAPSHOT) + "\n")
        self.assertIn("projection changed", self.cli("--apply-sha256", before, expected=1))
        outside = self.root / "outside.json"
        outside.write_bytes(self.metadata.read_bytes())
        link = self.checkout / "escape.json"
        link.symlink_to(outside)
        self.assertIn("Symbolic links", self.cli(source=link.name, expected=1))
        self.assertIn("relative EF metadata JSON", self.cli(source="../outside.json", expected=1))
        self.assertFalse(self.catalog.exists())


if __name__ == "__main__":
    unittest.main()
