"""D-05 migration approval safety contracts; PostgreSQL end-to-end is opt-in."""
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

from migration_safety import (
    _build_apply_sql,
    bundle_digest,
    classify_sql_risks,
    digest_json,
    ensure_base_history,
    inspect_bundle,
    migration_transaction_body,
    receipt_matches,
    sign_record,
    validate_restore_target,
    verify_bundle_binding,
    verify_signed_record,
)


class MigrationSafetyTests(unittest.TestCase):
    def make_bundle(self, root):
        migrations = root / "Migrations"
        migrations.mkdir(parents=True)
        (migrations / "20261130000100_InitialBusinessSchema.Designer.cs").write_text(
            '[Migration("20261130000100_InitialBusinessSchema")]\n'
            "partial class InitialBusinessSchema { }\n",
            encoding="utf-8",
        )
        sql = (
            "-- EF Core idempotent migration script\n"
            "BEGIN;\n"
            'CREATE TABLE "example" ("id" uuid NOT NULL);\n'
            'CREATE TABLE "__EFMigrationsHistory" ("MigrationId" character varying(150) NOT NULL);\n'
            'INSERT INTO "__EFMigrationsHistory" ("MigrationId") VALUES '
            "('20261130000100_InitialBusinessSchema');\n"
            "COMMIT;\n"
        )
        (root / "initial.sql").write_text(sql, encoding="utf-8")
        metadata = {
            "status": "ReviewRequired",
            "canApply": False,
            "provider": "Npgsql",
            "projectId": "crm",
            "baseMigrationId": None,
            "manifestDigest": "manifest-sha",
            "sqlSha256": hashlib.sha256(sql.encode("utf-8")).hexdigest(),
        }
        (root / "migration-review.json").write_text(json.dumps(metadata), encoding="utf-8")
        return root

    def test_bundle_is_content_addressed_and_extracts_one_ef_migration(self):
        with tempfile.TemporaryDirectory() as directory:
            bundle = self.make_bundle(Path(directory) / "bundle")
            info = inspect_bundle(bundle)
            self.assertEqual(info["migrationId"], "20261130000100_InitialBusinessSchema")
            self.assertEqual(len(info["bundleSha256"]), 64)
            self.assertEqual(info["projectId"], "crm")

    def test_one_byte_sql_change_after_review_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            bundle = self.make_bundle(Path(directory) / "bundle")
            original = inspect_bundle(bundle)
            sql_path = bundle / "initial.sql"
            sql_path.write_bytes(sql_path.read_bytes() + b" ")
            with self.assertRaisesRegex(ValueError, "SQL checksum mismatch"):
                inspect_bundle(bundle)
            self.assertNotEqual(original["bundleSha256"], bundle_digest(bundle))

    def test_non_sql_bundle_change_also_changes_bundle_digest(self):
        with tempfile.TemporaryDirectory() as directory:
            bundle = self.make_bundle(Path(directory) / "bundle")
            first = bundle_digest(bundle)
            (bundle / "operator-note.txt").write_text("changed", encoding="utf-8")
            self.assertNotEqual(first, bundle_digest(bundle))

    def test_approval_is_bound_to_bundle_review_target_and_base(self):
        info = {
            "projectId": "crm",
            "migrationId": "20261130000100_InitialBusinessSchema",
            "bundleSha256": "bundle-sha",
            "sqlSha256": "sql-sha",
            "baseMigrationId": None,
        }
        review = {
            "projectId": "crm",
            "migrationId": info["migrationId"],
            "bundleSha256": info["bundleSha256"],
            "sqlSha256": info["sqlSha256"],
            "baseMigrationId": None,
            "reviewSha256": "review-sha",
            "targetFingerprint": "target-sha",
        }
        approval = {
            **info,
            "reviewSha256": "review-sha",
            "targetFingerprint": "target-sha",
        }
        verify_bundle_binding(approval, info, review)
        changed = dict(info, bundleSha256="tampered-bundle")
        with self.assertRaisesRegex(ValueError, "Review bundle mismatch"):
            verify_bundle_binding(approval, changed, review)

    def test_transaction_wrapper_is_required_and_removed_for_safe_rewrap(self):
        sql = "-- header\nBEGIN;\nCREATE TABLE x (id int);\nCOMMIT;\n-- footer\n"
        self.assertIn("CREATE TABLE x", migration_transaction_body(sql))
        with self.assertRaisesRegex(ValueError, "explicit outer transaction"):
            migration_transaction_body("CREATE TABLE x (id int);")

    def test_npgsql_history_bootstrap_moves_inside_the_apply_transaction(self):
        bootstrap = (
            'CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (\n'
            '    "MigrationId" character varying(150) NOT NULL,\n'
            '    "ProductVersion" character varying(32) NOT NULL,\n'
            '    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")\n);'
        )
        sql = "\ufeff" + bootstrap + "\nSTART TRANSACTION;\nCREATE TABLE sample (id uuid);\nCOMMIT;"
        self.assertIn(bootstrap, migration_transaction_body(sql))
        with self.assertRaisesRegex(ValueError, "explicit outer transaction"):
            migration_transaction_body("CREATE TABLE unexpected (id int);\n" + sql)
        with tempfile.TemporaryDirectory() as directory:
            bundle = self.make_bundle(Path(directory) / "bundle")
            info = inspect_bundle(bundle)
            info["sql"] = sql
            built = _build_apply_sql(info, "operator", "backup")
            self.assertLess(built.index("BEGIN;"), built.index(bootstrap))
            self.assertLess(built.index("BF_STALE_LINEAGE"), built.index(bootstrap))

    def test_incremental_source_lineage_and_checksums_must_match(self):
        first = "20261130000100_InitialBusinessSchema"
        second = "20261201000100_BusinessSchema2"
        with tempfile.TemporaryDirectory() as directory:
            root = self.make_bundle(Path(directory) / "bundle")
            migrations = root / "Migrations"
            previous = migrations / (first + ".Designer.cs")
            (migrations / (second + ".Designer.cs")).write_text('[Migration("' + second + '")]')
            info = root / "migration-review.json"
            metadata = json.loads(info.read_text())
            metadata.update(migrationIds=[first, second], migrationId=second, baseMigrationId=first,
                            scope="incremental-migration",
                            migrationFiles={p.name: hashlib.sha256(p.read_bytes()).hexdigest()
                                            for p in migrations.iterdir()})
            info.write_text(json.dumps(metadata))
            self.assertEqual(inspect_bundle(root)["baseHistory"], [first])
            metadata["baseMigrationId"] = None
            info.write_text(json.dumps(metadata))
            with self.assertRaisesRegex(ValueError, "lineage differs"):
                inspect_bundle(root)
            metadata["baseMigrationId"] = first
            info.write_text(json.dumps(metadata))
            previous.write_text(previous.read_text() + "\n// changed")
            with self.assertRaisesRegex(ValueError, "source inventory differs"):
                inspect_bundle(root)

    def test_destructive_sql_is_classified_for_explicit_acknowledgement(self):
        risks = classify_sql_risks(
            'ALTER TABLE "Lead" ALTER COLUMN "Name" SET NOT NULL; DROP TABLE "OldLead";'
        )
        self.assertTrue(any(item["severity"] == "high" for item in risks))
        self.assertEqual(classify_sql_risks("CREATE TABLE example (id uuid);"), [])

    def test_hmac_approval_record_detects_payload_tampering(self):
        key = b"k" * 32
        signed = sign_record({"actorId": "operator-1", "bundleSha256": "abc"}, key)
        self.assertEqual(verify_signed_record(signed, key)["actorId"], "operator-1")
        signed["payload"]["bundleSha256"] = "changed"
        with self.assertRaisesRegex(ValueError, "HMAC"):
            verify_signed_record(signed, key)

    def test_base_history_must_match_reviewed_revision(self):
        ensure_base_history(["20261129000100_Previous"], "20261129000100_Previous")
        ensure_base_history([], None)
        with self.assertRaisesRegex(ValueError, "Stale migration lineage"):
            ensure_base_history(["wrong", "latest"], "latest", ["right", "latest"])
        with self.assertRaisesRegex(ValueError, "Stale migration base"):
            ensure_base_history(["20261129000100_Previous"], None)

    def test_already_applied_receipt_requires_same_bundle_and_sql(self):
        info = {"projectId": "crm", "bundleSha256": "b", "sqlSha256": "s"}
        receipt = {"project_id": "crm", "bundle_sha256": "b", "sql_sha256": "s"}
        self.assertTrue(receipt_matches(receipt, info))
        self.assertFalse(receipt_matches(dict(receipt, sql_sha256="changed"), info))
        self.assertFalse(receipt_matches(None, info))

    def test_restore_target_must_be_explicit_disposable_database(self):
        self.assertEqual(validate_restore_target({"database": "crm_restore_test"})["database"], "crm_restore_test")
        with self.assertRaisesRegex(ValueError, "_restore_test"):
            validate_restore_target({"database": "production"})

    def test_apply_script_locks_checks_base_and_records_receipt_inside_transaction(self):
        with tempfile.TemporaryDirectory() as directory:
            bundle = self.make_bundle(Path(directory) / "bundle")
            info = inspect_bundle(bundle)
            script = _build_apply_sql(info, "operator-1", "backup-sha")
            self.assertIn("pg_advisory_lock", script)
            self.assertLess(script.index("BEGIN;"), script.index("DO $bf$"))
            self.assertIn("hashtext('businessforge:migration'), hashtext(current_database())", script)
            self.assertIn("BF_STALE_BASE", script)
            self.assertIn("BF_ALREADY_APPLIED", script)
            self.assertLess(
                script.index("INSERT INTO public.businessforge_migration_receipts"),
                script.rindex("COMMIT;"),
            )
            self.assertIn("pg_advisory_unlock", script)


if __name__ == "__main__":
    unittest.main()
