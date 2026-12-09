"""C-01: TypeScript metadata imports never execute or alter a checkout."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLI = ROOT / "scripts/businessforge_cli.py"

SOURCE = """// An exported API DTO.
export interface Customer {
  id: string;
  name: string;
  enabled?: boolean;
  balance: number;
}
"""


class TypeScriptMetadataTests(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory(prefix="bf-typescript-import-")
        self.addCleanup(scratch.cleanup)
        self.root = Path(scratch.name).resolve()
        self.checkout = self.root / "checkout"
        subprocess.run(["git", "init", "-q", str(self.checkout)], check=True)
        self.catalog = self.root / "catalog"
        self.declaration = self.checkout / "customer.model.ts"
        self.declaration.write_text(SOURCE)

    def run_cli(self, *args, path="customer.model.ts", expected=0):
        result = subprocess.run(
            [sys.executable, str(CLI), "projects", "import", str(self.checkout), "--slug", "customer",
             "--root", str(self.catalog), "--typescript-relative", path, *args],
            capture_output=True, text=True, check=False)
        self.assertEqual(result.returncode, expected, result.stderr)
        return json.loads(result.stdout) if result.returncode == 0 else result.stderr

    def test_preview_then_apply_keeps_custom_checkout_source_and_reports_provenance(self):
        extra = self.checkout / "app.ts"
        extra.write_text('throw new Error("Never execute project code");')
        before = [p.read_bytes() for p in (self.declaration, extra)]
        review = self.run_cli()
        self.assertEqual(review["status"], "MetadataPreview")
        self.assertEqual(review["detected"]["typescript"], [self.declaration.name])
        self.assertFalse(self.catalog.exists())
        entity, = review["manifest"]["entities"]
        self.assertEqual(entity["primaryKey"], "Id")
        self.assertEqual(entity["fields"][-1], {"name": "Balance", "type": "double", "required": True})
        self.assertEqual(review["provenance"][0]["fields"][2], {"line": 5, "field": "Enabled", "wireName": "enabled"})
        self.assertEqual(self.run_cli("--apply-sha256", review["reviewSha256"])["status"], "Imported")
        self.assertEqual([p.read_bytes() for p in (self.declaration, extra)], before)
        self.assertEqual(json.loads((self.catalog / "customer.json").read_text()), review["manifest"])
        self.assertIn("already exists", self.run_cli("--apply-sha256", review["reviewSha256"], expected=1))

    def test_unmapped_syntax_is_not_guessed_or_evaluated(self):
        for suffix in ('import "./app";\n', '/*\nexport interface Hidden {\n  id: string;\n}\n*/\n',
                       'export interface Extends extends Customer {\n}\n',
                       'export interface Other {\n  id: string;\n  items: Customer[];\n}\n'):
            with self.subTest(suffix=suffix):
                self.declaration.write_text(SOURCE + suffix)
                preview = self.run_cli()
                self.assertEqual(preview["status"], "NoSupportedEntities")
                self.assertTrue(preview["unmapped"])
                self.assertIn("No supported entity", self.run_cli("--apply-sha256", preview["reviewSha256"], expected=1))
                self.assertFalse(self.catalog.exists())

    def test_sha_is_bound_to_declared_source_and_paths_cannot_escape(self):
        self.make_external_link()
        self.assertIn("not allowed", self.run_cli(path="escape.ts", expected=1))
        self.assertIn("relative TypeScript", self.run_cli(path="../outside.ts", expected=1))
        digest = self.run_cli()["reviewSha256"]
        self.declaration.write_text(SOURCE + "// updated\n")
        self.assertIn("projection changed", self.run_cli("--apply-sha256", digest, expected=1))
        self.assertFalse(self.catalog.exists())

    def make_external_link(self):
        outside = self.root / "outside.ts"
        outside.write_text(SOURCE)
        link = self.checkout / "escape.ts"
        link.symlink_to(outside)


if __name__ == "__main__":
    unittest.main()
