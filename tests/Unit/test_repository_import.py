"""C-01: project import from bounded OpenAPI JSON without executing the checkout."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from businessforge_cli import inspect_checkout
from generation_artifacts import inventory


class MetadataImportTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="bf-metadata-import-")
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.checkout = self.root / "checkout"
        subprocess.run(["git", "init", "-q", str(self.checkout)], check=True)
        self.catalog = self.root / "catalog"
        self.api = self.checkout / "openapi.json"
        self.document = {
            "openapi": "3.1.0",
            "paths": {"/ignored": {"get": {}}},
            "components": {"schemas": {
                "Customer": {"type": "object", "required": ["id", "name"], "properties": {
                    "id": {"type": "string", "format": "uuid"},
                    "name": {"type": "string"},
                    "details": {"$ref": "https://external.invalid/never-read.json"},
                    "phone": {"type": ["string", "null"]},
                }},
                "RequiredReference": {"type": "object", "required": ["id", "other"], "properties": {
                    "id": {"type": "integer"}, "other": {"$ref": "#/components/schemas/Customer"},
                }},
            }},
        }
        self.write_api()

    def write_api(self):
        self.api.write_text(json.dumps(self.document), encoding="utf-8")

    def preview(self, **kwargs):
        return inspect_checkout(self.checkout, self.catalog, "business.json", metadata_slug="customer_import", **kwargs)

    def test_openapi_proposes_scalar_fields_with_provenance_and_applies_read_only(self):
        (self.checkout / "CrmDbContext.cs").write_text("// real storage mapping not inferred")
        (self.checkout / "models.d.ts").write_text("// real business type not inferred")
        before = inventory(self.checkout)
        preview = self.preview()
        self.assertEqual(preview["status"], "MetadataPreview")
        self.assertFalse(self.catalog.exists())
        self.assertEqual(preview["detected"]["ef"], ["CrmDbContext.cs"])
        self.assertEqual(preview["detected"]["typescript"], ["models.d.ts"])
        self.assertEqual([e["name"] for e in preview["manifest"]["entities"]], ["Customer"])
        fields = {f["name"]: f for f in preview["manifest"]["entities"][0]["fields"]}
        self.assertEqual(fields["Id"]["type"], "uuid")
        self.assertFalse(fields["Phone"]["required"])
        self.assertNotIn("Details", fields)
        self.assertEqual(preview["manifest"]["features"], [])
        self.assertIn("Reference resolution", preview["unsupported"])
        pointers = [p["pointer"] for p in preview["unmapped"]]
        self.assertIn("/components/schemas/Customer/properties/details", pointers)
        self.assertIn("/components/schemas/RequiredReference", pointers)
        self.assertEqual(preview["provenance"][0]["fields"][0]["wireName"], "id")
        result = self.preview(apply_sha256=preview["reviewSha256"])
        self.assertEqual(result["status"], "Imported")
        self.assertEqual(json.loads((self.catalog / "customer_import.json").read_text()), preview["manifest"])
        self.assertEqual(inventory(self.checkout), before)
        with self.assertRaises(FileExistsError):
            self.preview(apply_sha256=preview["reviewSha256"])

    def test_review_hash_blocks_changes_and_multiple_candidates_require_selection(self):
        digest = self.preview()["reviewSha256"]
        self.document["components"]["schemas"]["Customer"]["properties"]["name"]["description"] = "changed"
        self.write_api()
        with self.assertRaisesRegex(ValueError, "projection changed"):
            self.preview(apply_sha256=digest)
        self.assertFalse(self.catalog.exists())
        (self.checkout / "swagger.json").write_text("{}")
        choice = self.preview()
        self.assertEqual(choice["status"], "MetadataSelectionRequired")
        self.assertEqual(choice["detected"]["openApi"], ["openapi.json", "swagger.json"])
        self.assertEqual(self.preview(openapi_relative="openapi.json")["status"], "MetadataPreview")

    def test_symlinks_traversal_or_oversized_json_cannot_leak_outside_checkout(self):
        external = self.root / "private.json"
        external.write_text("{}")
        (self.checkout / "swagger.json").symlink_to(external)
        self.assertEqual(self.preview()["detected"]["openApi"], ["openapi.json"])
        with self.assertRaisesRegex(ValueError, "Symbolic links"):
            self.preview(openapi_relative="swagger.json")
        with self.assertRaisesRegex(ValueError, "relative JSON"):
            self.preview(openapi_relative="../private.json")
        self.api.write_bytes(b"x" * (4 * 1024 * 1024 + 1))
        with self.assertRaisesRegex(ValueError, "4 MiB"):
            self.preview()
        self.assertFalse(self.catalog.exists())

    def test_scan_bound_prevents_silent_selection_and_keeps_explicit_import_available(self):
        (self.checkout / "more.ts").write_text("file")
        with patch("repository_import.MAX_ENTRIES", 1):
            result = self.preview()
            self.assertTrue(result["scanTruncated"])
            self.assertEqual(result["status"], "MetadataSelectionRequired")
            self.assertEqual(self.preview(openapi_relative=self.api.name)["status"], "MetadataPreview")


if __name__ == "__main__":
    unittest.main()
