#!/usr/bin/env python3
"""Opt-in D-05 PostgreSQL proof: backup restore, explicit apply, idempotent retry and tamper rejection.

Run only against disposable databases named *_migration_test and *_restore_test.
This script changes the migration-test database and cleans/replaces objects in the
restore-test database. It is intentionally excluded from normal FullBuild/CI.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLI = ROOT / "scripts/migration_safety.py"


def run(*args, expect_success=True):
    result = subprocess.run(
        [sys.executable, str(CLI), *map(str, args)],
        cwd=ROOT,
        capture_output=True,
        text=True,
        env=os.environ.copy(),
        timeout=1200,
    )
    if expect_success and result.returncode:
        raise RuntimeError(result.stderr or result.stdout)
    if not expect_success and result.returncode == 0:
        raise AssertionError("Tampered bundle unexpectedly passed the approval gate")
    return result


def main():
    if os.environ.get("BUSINESSFORGE_MIGRATION_TEST_MODE") != "1":
        raise SystemExit("Set BUSINESSFORGE_MIGRATION_TEST_MODE=1 to acknowledge disposable test databases")
    for name in (
        "BUSINESSFORGE_MIGRATION_DSN",
        "BUSINESSFORGE_RESTORE_TEST_DSN",
        "BUSINESSFORGE_OPERATOR_ID",
        "BUSINESSFORGE_MIGRATION_APPROVAL_KEY",
    ):
        if not os.environ.get(name):
            raise SystemExit("Missing required environment variable: " + name)
    if len(os.environ["BUSINESSFORGE_MIGRATION_APPROVAL_KEY"].encode("utf-8")) < 32:
        raise SystemExit("BUSINESSFORGE_MIGRATION_APPROVAL_KEY must contain at least 32 bytes")

    parser = __import__("argparse").ArgumentParser(description=__doc__)
    parser.add_argument("--bundle", type=Path, required=True)
    args = parser.parse_args()
    bundle = args.bundle.resolve(strict=True)

    from urllib.parse import urlsplit
    source_name = urlsplit(os.environ["BUSINESSFORGE_MIGRATION_DSN"]).path.rsplit("/", 1)[-1]
    restore_name = urlsplit(os.environ["BUSINESSFORGE_RESTORE_TEST_DSN"]).path.rsplit("/", 1)[-1]
    if not source_name.endswith("_migration_test") or not restore_name.endswith("_restore_test"):
        raise SystemExit("Source DB must end with _migration_test and restore DB must end with _restore_test")
    if source_name == restore_name:
        raise SystemExit("Source and restore databases must be different")

    with tempfile.TemporaryDirectory(prefix="businessforge-d05-") as directory:
        work = Path(directory)
        review_path = work / "review.json"
        backup_path = work / "pre-migration.dump"
        manifest_path = Path(str(backup_path) + ".manifest.json")
        approval_path = work / "approval.json"

        review = json.loads(run("review", "--bundle", bundle, "--output", review_path).stdout)
        if review["status"] != "ReviewRequired":
            raise AssertionError("Expected a fresh migration target; got " + review["status"])

        backup_result = json.loads(run("backup", "--review", review_path, "--output", backup_path).stdout)
        restore_result = json.loads(run(
            "restore-verify", "--manifest", manifest_path, "--backup", backup_path
        ).stdout)
        if not restore_result.get("restoreVerified"):
            raise AssertionError("PostgreSQL backup restore verification did not pass")

        approve_args = [
            "approve", "--review", review_path, "--bundle", bundle,
            "--backup-manifest", manifest_path, "--backup", backup_path,
            "--output", approval_path, "--confirm", review["approvalChallenge"],
        ]
        if any(item["severity"] == "high" for item in review["risks"]):
            approve_args.append("--allow-destructive")
        run(*approve_args)

        first = json.loads(run(
            "apply", "--bundle", bundle, "--review", review_path,
            "--approval", approval_path, "--backup-manifest", manifest_path,
            "--backup", backup_path,
        ).stdout)
        second = json.loads(run(
            "apply", "--bundle", bundle, "--review", review_path,
            "--approval", approval_path, "--backup-manifest", manifest_path,
            "--backup", backup_path,
        ).stdout)
        if first.get("status") != "Applied" or second.get("status") != "AlreadyApplied":
            raise AssertionError("Expected Applied then AlreadyApplied, got " + repr((first, second)))

        tampered = work / "tampered-bundle"
        shutil.copytree(bundle, tampered)
        with (tampered / "initial.sql").open("ab") as stream:
            stream.write(b" ")
        rejected = run(
            "apply", "--bundle", tampered, "--review", review_path,
            "--approval", approval_path, "--backup-manifest", manifest_path,
            "--backup", backup_path,
            expect_success=False,
        )
        if "checksum mismatch" not in (rejected.stderr + rejected.stdout).lower():
            raise AssertionError("Tampered SQL was rejected for an unexpected reason")

        print(json.dumps({
            "status": "Passed",
            "migrationId": review["migrationId"],
            "sourceDatabase": source_name,
            "restoreDatabase": restore_name,
            "backupSha256": backup_result["backupSha256"],
            "restoreVerified": True,
            "firstApply": first["status"],
            "secondApply": second["status"],
            "tamperedSqlRejected": True,
        }, indent=2))


if __name__ == "__main__":
    main()
