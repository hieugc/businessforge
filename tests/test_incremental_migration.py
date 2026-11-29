"""D-03 incremental migration contract tests (no database or SDK required)."""
import hashlib
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from migration_preview import (ef_flags, pending_model_changes, script_command,
                               load_baseline, migration_ids, migration_inventory,
                               validate_sql)

ID = "20261130000100_InitialBusinessSchema"
NEXT = "20261130000200_BusinessSchema2"

class IncrementalMigrationTests(unittest.TestCase):
    def make_baseline(self, root):
        folder = root / "Migrations"
        folder.mkdir()
        (folder / (ID + ".cs")).write_text("migration")
        (folder / (ID + ".Designer.cs")).write_text('[Migration("' + ID + '")]')
        (folder / "CrmDbContextModelSnapshot.cs").write_text("snapshot")
        sql = b"CREATE TABLE example(id int);"
        (root / "initial.sql").write_bytes(sql)
        review = dict(validate_sql(sql), projectId="crm", manifestDigest="revision-a",
                      migrationId=ID, migrationIds=[ID],
                      migrationFiles=migration_inventory(folder))
        (root / "migration-review.json").write_text(json.dumps(review))
        return root

    def test_script_only_covers_base_to_new_migration(self):
        flags = ef_flags("CrmDbContext", Path("infra.csproj"), Path("web.csproj"))
        cmd = script_command(flags, ID, NEXT, "initial.sql")
        self.assertEqual(cmd[:6], ["dotnet", "ef", "migrations", "script", ID, NEXT])
        self.assertIn("--idempotent", cmd)
        self.assertNotIn("update", cmd)

    def test_unchanged_model_uses_ef_check_and_does_not_scaffold(self):
        with patch("migration_preview.run", return_value="No changes"):
            self.assertFalse(pending_model_changes(["flags"], Path(".")))

    def test_pending_model_change_is_distinguished_from_tool_failure(self):
        pending = subprocess.CalledProcessError(1, ["dotnet"], output="Changes have been made to the model since the last migration. Add a new migration.", stderr="")
        with patch("migration_preview.run", side_effect=pending):
            self.assertTrue(pending_model_changes([], Path(".")))
        failed = subprocess.CalledProcessError(1, ["dotnet"], output="Build failed", stderr="")
        with patch("migration_preview.run", side_effect=failed):
            with self.assertRaises(subprocess.CalledProcessError):
                pending_model_changes([], Path("."))

    def test_baseline_is_bound_to_project_and_inventory(self):
        with tempfile.TemporaryDirectory() as directory:
            root = self.make_baseline(Path(directory))
            receipt = load_baseline(root, "crm")
            self.assertEqual(receipt["migrationId"], ID)
            with self.assertRaisesRegex(ValueError, "project"):
                load_baseline(root, "hrm")
            (root / "Migrations" / "CrmDbContextModelSnapshot.cs").write_text("tampered")
            with self.assertRaisesRegex(ValueError, "inventory"):
                load_baseline(root, "crm")

    def test_baseline_rejects_modified_sql(self):
        with tempfile.TemporaryDirectory() as directory:
            root = self.make_baseline(Path(directory))
            (root / "initial.sql").write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "checksum"):
                load_baseline(root, "crm")

    def test_migration_lineage_is_sorted_and_snapshot_is_mandatory(self):
        with tempfile.TemporaryDirectory() as directory:
            root = self.make_baseline(Path(directory)) / "Migrations"
            (root / (NEXT + ".cs")).write_text("next")
            (root / (NEXT + ".Designer.cs")).write_text('[Migration("' + NEXT + '")]')
            self.assertEqual(migration_ids(root), [ID, NEXT])
            (root / "CrmDbContextModelSnapshot.cs").unlink()
            with self.assertRaisesRegex(ValueError, "snapshot"):
                migration_ids(root)

    def test_destructive_sql_is_high_risk_and_never_approved(self):
        result = validate_sql(b'ALTER TABLE "Lead" DROP COLUMN "Note";')
        self.assertTrue(any(r["severity"] == "high" for r in result["risks"]))
        self.assertFalse(result["canApply"])

if __name__ == "__main__":
    unittest.main()
