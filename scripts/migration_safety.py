#!/usr/bin/env python3
"""Review, back up, approve and explicitly apply an immutable EF Core migration bundle.

This command is deliberately separate from FullBuild. It executes only the reviewed
SQL bytes, targets one bound PostgreSQL database, requires a verified backup, and
records an application receipt in the same migration transaction.
"""
import argparse
import datetime as dt
import hashlib
import hmac
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from urllib.parse import parse_qs, unquote, urlsplit

KEY_ENV = "BUSINESSFORGE_MIGRATION_APPROVAL_KEY"
ACTOR_ENV = "BUSINESSFORGE_OPERATOR_ID"
DEFAULT_TARGET_ENV = "BUSINESSFORGE_MIGRATION_DSN"
DEFAULT_RESTORE_ENV = "BUSINESSFORGE_RESTORE_TEST_DSN"
RECEIPT_TABLE = "public.businessforge_migration_receipts"
MAX_BACKUP_AGE_SECONDS = 24 * 60 * 60
APPROVAL_TTL_MINUTES = 15


def canonical_json(value):
    return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")


def digest_bytes(value):
    return hashlib.sha256(value).hexdigest()


def digest_json(value):
    return digest_bytes(canonical_json(value))


def utc_now():
    return dt.datetime.now(dt.timezone.utc)


def utc_text(value=None):
    value = value or utc_now()
    return value.astimezone(dt.timezone.utc).isoformat(timespec="seconds").replace("+00:00", "Z")


def parse_utc(value):
    return dt.datetime.fromisoformat(value.replace("Z", "+00:00")).astimezone(dt.timezone.utc)


def write_json(path, value, replace=False):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    if path.exists() and not replace:
        raise FileExistsError("Refusing to overwrite " + str(path))
    temporary = path.with_name(path.name + ".tmp")
    temporary.write_text(json.dumps(value, indent=2, sort_keys=True) + "\n", encoding="utf-8")
    os.replace(temporary, path)


def approval_key():
    value = os.environ.get(KEY_ENV, "")
    if len(value.encode("utf-8")) < 32:
        raise ValueError(KEY_ENV + " must contain at least 32 UTF-8 bytes")
    return value.encode("utf-8")


def actor_id():
    value = os.environ.get(ACTOR_ENV, "").strip()
    if not value:
        raise ValueError(ACTOR_ENV + " must identify the approving operator")
    return value


def sign_record(payload, key=None):
    key = key or approval_key()
    signature = hmac.new(key, canonical_json(payload), hashlib.sha256).hexdigest()
    return {"payload": payload, "signature": signature}


def verify_signed_record(record, key=None):
    key = key or approval_key()
    if not isinstance(record, dict) or not isinstance(record.get("payload"), dict):
        raise ValueError("Signed record is malformed")
    expected = hmac.new(key, canonical_json(record["payload"]), hashlib.sha256).hexdigest()
    if not hmac.compare_digest(str(record.get("signature", "")), expected):
        raise ValueError("Signed record HMAC verification failed")
    return record["payload"]


def _walk_bundle(bundle):
    supplied = Path(bundle)
    if supplied.is_symlink():
        raise ValueError("Migration bundle root cannot be a symlink")
    bundle = supplied.resolve(strict=True)
    if not bundle.is_dir():
        raise ValueError("Migration bundle must be a real directory")
    files = []
    for path in sorted(bundle.rglob("*")):
        if path.is_symlink():
            raise ValueError("Symlinks are forbidden in migration bundles")
        if path.is_file():
            files.append((path.relative_to(bundle).as_posix(), path))
    if not files:
        raise ValueError("Migration bundle is empty")
    return bundle, files


def bundle_digest(bundle):
    root, files = _walk_bundle(bundle)
    hasher = hashlib.sha256()
    for relative, path in files:
        hasher.update(relative.encode("utf-8"))
        hasher.update(b"\0")
        hasher.update(path.read_bytes())
        hasher.update(b"\0")
    return hasher.hexdigest()


def migration_ids_from_bundle(bundle):
    root, files = _walk_bundle(bundle)
    candidates = set()
    for relative, path in files:
        if path.suffix != ".cs":
            continue
        source = path.read_text(encoding="utf-8")
        candidates.update(re.findall(r'\[Migration\(\s*"([^"]+)"\s*\)\]', source))
    if not candidates:
        for relative, path in files:
            if path.suffix == ".cs":
                match = re.match(r"^(\d{14}_[A-Za-z0-9_]+)(?:\.Designer)?\.cs$", path.name)
                if match:
                    candidates.add(match.group(1))
    if not candidates or any(not re.fullmatch(r"\d{14}_[A-Za-z0-9_]+", value) for value in candidates):
        raise ValueError("Invalid or missing EF migration IDs in the bundle")
    return sorted(candidates)


def migration_id_from_bundle(bundle):
    ids = migration_ids_from_bundle(bundle)
    if len(ids) != 1:
        raise ValueError("Expected exactly one EF migration ID in the legacy bundle")
    return ids[0]


def _strip_leading_comments(sql):
    offset = 0
    while True:
        while offset < len(sql) and sql[offset].isspace():
            offset += 1
        if sql.startswith("--", offset):
            end = sql.find("\n", offset)
            offset = len(sql) if end < 0 else end + 1
            continue
        if sql.startswith("/*", offset):
            end = sql.find("*/", offset + 2)
            if end < 0:
                raise ValueError("Unterminated SQL comment")
            offset = end + 2
            continue
        return sql[offset:], offset


def _strip_trailing_comments(sql):
    end = len(sql)
    while True:
        while end and sql[end - 1].isspace():
            end -= 1
        if end >= 2 and sql[end - 2:end] == "*/":
            start = sql.rfind("/*", 0, end - 2)
            if start < 0:
                raise ValueError("Unmatched trailing SQL comment")
            end = start
            continue
        line_start = sql.rfind("\n", 0, end) + 1
        if sql[line_start:end].lstrip().startswith("--"):
            end = line_start
            continue
        return sql[:end]


# Npgsql emits this bootstrap before BEGIN for an idempotent initial migration.
# Preserve its bytes but move this exact statement inside our guarded transaction.
_NPGSQL_HISTORY_BOOTSTRAP = re.compile(
    r'CREATE\s+TABLE\s+IF\s+NOT\s+EXISTS\s+"__EFMigrationsHistory"\s*\('
    r'\s*"MigrationId"\s+character\s+varying\(150\)\s+NOT\s+NULL\s*,'
    r'\s*"ProductVersion"\s+character\s+varying\(32\)\s+NOT\s+NULL\s*,'
    r'\s*CONSTRAINT\s+"PK___EFMigrationsHistory"\s+PRIMARY\s+KEY\s*\("MigrationId"\)\s*\)\s*;',
    re.I,
)


def migration_transaction_body(sql):
    sql = sql.removeprefix("\ufeff")
    if not sql.strip():
        raise ValueError("EF migration SQL is empty")
    if re.search(r"(?m)^\s*\\", sql):
        raise ValueError("psql meta-commands are not allowed in migration SQL")
    leading, offset = _strip_leading_comments(sql)
    bootstrap = _NPGSQL_HISTORY_BOOTSTRAP.match(leading)
    preamble = ""
    if bootstrap:
        preamble = bootstrap.group() + "\n"
        leading, skipped = _strip_leading_comments(leading[bootstrap.end():])
        offset += bootstrap.end() + skipped
    begin = re.match(r"(?is)(?:BEGIN|START\s+TRANSACTION)\s*;", leading)
    if not begin:
        raise ValueError("Migration SQL must have an explicit outer transaction")
    trimmed = _strip_trailing_comments(sql)
    commit = re.search(r"(?is)\bCOMMIT\s*;\s*$", trimmed)
    if not commit or commit.start() <= offset + begin.end():
        raise ValueError("Migration SQL must end with one outer COMMIT")
    return preamble + trimmed[offset + begin.end():commit.start()]


def classify_sql_risks(sql):
    clean = re.sub(r"/\*.*?\*/", " ", sql, flags=re.S)
    clean = re.sub(r"--[^\n]*", " ", clean)
    clean = re.sub(r"'(?:''|[^'])*'", "''", clean)
    patterns = [
        (r"\bDROP\s+(?:TABLE|COLUMN|SCHEMA|INDEX|CONSTRAINT|TYPE|DATABASE)\b", "high", "Destructive DROP operation"),
        (r"\bTRUNCATE\s+(?:TABLE\s+)?", "high", "TRUNCATE can remove existing data"),
        (r"\bDELETE\s+FROM\b", "high", "DELETE can remove existing data"),
        (r"\bALTER\s+TABLE\b[^;]*\bSET\s+NOT\s+NULL\b", "high", "Required-column change may fail without backfill"),
        (r"\bALTER\s+TABLE\b[^;]*\bALTER\s+COLUMN\b[^;]*\bTYPE\b", "high", "Column type change requires compatibility review"),
        (r"\bALTER\s+TABLE\b[^;]*\bRENAME\b", "medium", "Rename requires compatibility review"),
    ]
    risks = []
    for expression, severity, reason in patterns:
        if re.search(expression, clean, flags=re.I | re.S):
            risks.append({"severity": severity, "reason": reason, "pattern": expression})
    return risks


def inspect_bundle(bundle):
    root, files = _walk_bundle(bundle)
    sql_path = root / "initial.sql"
    review_path = root / "migration-review.json"
    if not sql_path.is_file() or not review_path.is_file():
        raise ValueError("Bundle must contain initial.sql and migration-review.json")
    sql = sql_path.read_bytes()
    metadata = json.loads(review_path.read_text(encoding="utf-8"))
    actual_sql_sha = digest_bytes(sql)
    if metadata.get("sqlSha256") != actual_sql_sha:
        raise ValueError("Migration SQL checksum mismatch; bundle changed after preview")
    if metadata.get("status") != "ReviewRequired" or metadata.get("canApply") is not False:
        raise ValueError("Migration preview must remain ReviewRequired and canApply=false")
    if metadata.get("provider") != "Npgsql":
        raise ValueError("Only the reviewed Npgsql provider is supported")
    project = metadata.get("projectId")
    if not isinstance(project, str) or not re.fullmatch(r"[a-z][a-z0-9_]*", project):
        raise ValueError("Migration preview has an invalid projectId")
    if "migrationIds" in metadata:
        ids = migration_ids_from_bundle(root)
        expected_base = ids[-2] if len(ids) > 1 else None
        expected_scope = "incremental-migration" if expected_base else "initial-migration-only"
        if (metadata.get("migrationIds") != ids or metadata.get("baseMigrationId") != expected_base
                or metadata.get("scope") != expected_scope or metadata.get("migrationId") != ids[-1]):
            raise ValueError("Migration lineage differs from migration-review.json")
        inventory = {relative.removeprefix("Migrations/"): digest_bytes(path.read_bytes())
                     for relative, path in files if relative.startswith("Migrations/")}
        if metadata.get("migrationFiles") != inventory or not inventory:
            raise ValueError("Migration source inventory differs from migration-review.json")
        migration_id = ids[-1]
    else:
        migration_id = migration_id_from_bundle(root)
        if metadata.get("baseMigrationId") is not None:
            raise ValueError("Incremental bundles require a verified migration lineage")
        ids = [migration_id]
    if metadata.get("migrationId") and metadata["migrationId"] != migration_id:
        raise ValueError("Migration ID differs from migration-review.json")
    migration_transaction_body(sql.decode("utf-8-sig"))
    return {
        "root": root,
        "projectId": project,
        "migrationId": migration_id,
        "baseHistory": ids[:-1],
        "baseMigrationId": metadata.get("baseMigrationId"),
        "manifestDigest": metadata.get("manifestDigest"),
        "sqlSha256": actual_sql_sha,
        "bundleSha256": bundle_digest(root),
        "sql": sql.decode("utf-8-sig"),
        "risks": classify_sql_risks(sql.decode("utf-8-sig")),
    }


def verify_bundle_binding(approval, info, review):
    review_expected = {
        "projectId": info["projectId"],
        "migrationId": info["migrationId"],
        "bundleSha256": info["bundleSha256"],
        "sqlSha256": info["sqlSha256"],
        "baseMigrationId": info["baseMigrationId"],
    }
    for key, value in review_expected.items():
        if review.get(key) != value:
            raise ValueError("Review bundle mismatch: " + key)
    expected = {
        "projectId": info["projectId"],
        "migrationId": info["migrationId"],
        "bundleSha256": info["bundleSha256"],
        "sqlSha256": info["sqlSha256"],
        "reviewSha256": review["reviewSha256"],
        "targetFingerprint": review["targetFingerprint"],
        "baseMigrationId": review["baseMigrationId"],
    }
    for key, value in expected.items():
        if approval.get(key) != value:
            raise ValueError("Approval binding mismatch: " + key)


def ensure_base_history(migrations, expected_base, expected_history=None):
    actual = migrations[-1] if migrations else None
    if actual != expected_base:
        raise ValueError("Stale migration base: expected " + str(expected_base) + ", found " + str(actual))
    if expected_history is not None and migrations != expected_history:
        raise ValueError("Stale migration lineage: applied history differs from the approved base")


def receipt_matches(receipt, info):
    return bool(receipt) and (
        receipt.get("project_id") == info["projectId"]
        and receipt.get("bundle_sha256") == info["bundleSha256"]
        and receipt.get("sql_sha256") == info["sqlSha256"]
    )


def validate_restore_target(identity):
    name = identity.get("database", "")
    if not name.endswith("_restore_test"):
        raise ValueError("Restore target database name must end with _restore_test")
    return identity


def _dsn_environment(variable):
    dsn = os.environ.get(variable, "")
    if not dsn:
        raise ValueError(variable + " must contain a PostgreSQL URI; the URI is read from the environment, not argv")
    parsed = urlsplit(dsn)
    if parsed.scheme not in ("postgres", "postgresql") or not parsed.hostname or not parsed.path.strip("/"):
        raise ValueError(variable + " must be a postgresql://user:password@host:port/database URI")
    env = os.environ.copy()
    env["PGHOST"] = parsed.hostname
    env["PGDATABASE"] = unquote(parsed.path.lstrip("/"))
    if parsed.port:
        env["PGPORT"] = str(parsed.port)
    if parsed.username:
        env["PGUSER"] = unquote(parsed.username)
    if parsed.password is not None:
        env["PGPASSWORD"] = unquote(parsed.password)
    mappings = {
        "sslmode": "PGSSLMODE", "sslrootcert": "PGSSLROOTCERT",
        "sslcert": "PGSSLCERT", "sslkey": "PGSSLKEY",
        "connect_timeout": "PGCONNECT_TIMEOUT", "application_name": "PGAPPNAME",
    }
    query = parse_qs(parsed.query)
    for source, target in mappings.items():
        if source in query:
            env[target] = query[source][-1]
    env.setdefault("PGCONNECT_TIMEOUT", "10")
    env["PGAPPNAME"] = "businessforge-migration-safety"
    return env


def _run_tool(name, args, env, input_text=None):
    if not shutil.which(name):
        raise RuntimeError(name + " is required; install PostgreSQL client tools")
    result = subprocess.run(
        [name, *[str(arg) for arg in args]],
        input=input_text,
        capture_output=True,
        text=True,
        env=env,
        timeout=900,
    )
    if result.returncode:
        message = (result.stderr or result.stdout or "unknown PostgreSQL client error").strip()
        raise RuntimeError(name + " failed: " + message[-1600:])
    return result.stdout.strip()


def _psql(env, sql):
    return _run_tool("psql", ["-X", "-v", "ON_ERROR_STOP=1", "-A", "-t", "-c", sql], env)


def target_state(dsn_env):
    env = _dsn_environment(dsn_env)
    identity_json = _psql(env, "SELECT json_build_object('database', current_database(), 'user', current_user, 'serverAddress', COALESCE(inet_server_addr()::text, 'local'), 'serverPort', COALESCE(inet_server_port(), 0))::text")
    identity = json.loads(identity_json)
    fingerprint = digest_json(identity)
    exists = _psql(env, "SELECT to_regclass('public.\"__EFMigrationsHistory\"') IS NOT NULL")
    migrations = []
    if exists == "t":
        raw = _psql(env, "SELECT COALESCE(json_agg(\"MigrationId\" ORDER BY \"MigrationId\"), '[]'::json)::text FROM public.\"__EFMigrationsHistory\"")
        migrations = json.loads(raw)
    return env, identity, fingerprint, migrations


def read_receipt(env, migration_id):
    exists = _psql(env, "SELECT to_regclass('" + RECEIPT_TABLE + "') IS NOT NULL")
    if exists != "t":
        return None
    query = (
        "SELECT json_build_object('migration_id', migration_id, 'project_id', project_id, "
        "'bundle_sha256', bundle_sha256, 'sql_sha256', sql_sha256, "
        "'base_migration_id', base_migration_id, 'actor_id', actor_id, "
        "'backup_sha256', backup_sha256)::text FROM " + RECEIPT_TABLE
        + " WHERE migration_id = " + sql_literal(migration_id)
    )
    result = _psql(env, query)
    return json.loads(result) if result else None


def sql_literal(value):
    if value is None:
        return "NULL"
    return "'" + str(value).replace("'", "''") + "'"


def _review_digest(review):
    unsigned = dict(review)
    unsigned.pop("reviewSha256", None)
    return digest_json(unsigned)


def read_review(path):
    review = json.loads(Path(path).read_text(encoding="utf-8"))
    if review.get("reviewSha256") != _review_digest(review):
        raise ValueError("Review artifact checksum mismatch")
    return review


def create_review(bundle, output, dsn_env):
    info = inspect_bundle(bundle)
    env, identity, fingerprint, migrations = target_state(dsn_env)
    if info["migrationId"] in migrations:
        receipt = read_receipt(env, info["migrationId"])
        if receipt_matches(receipt, info):
            status = "AlreadyApplied"
        else:
            raise ValueError("Migration exists in EF history without a matching BusinessForge receipt")
    else:
        ensure_base_history(migrations, info["baseMigrationId"], info["baseHistory"])
        status = "ReviewRequired"
    challenge_prefix = "APPROVE-DESTRUCTIVE" if any(r["severity"] == "high" for r in info["risks"]) else "APPROVE"
    review = {
        "schemaVersion": 1,
        "status": status,
        "projectId": info["projectId"],
        "migrationId": info["migrationId"],
        "baseMigrationId": info["baseMigrationId"],
        "manifestDigest": info["manifestDigest"],
        "bundleSha256": info["bundleSha256"],
        "sqlSha256": info["sqlSha256"],
        "target": identity,
        "targetFingerprint": fingerprint,
        "observedAppliedMigrations": migrations,
        "risks": info["risks"],
        "backupRequired": True,
        "createdUtc": utc_text(),
    }
    if status == "ReviewRequired":
        review["approvalChallenge"] = challenge_prefix + " " + info["projectId"] + " " + info["bundleSha256"][:12]
    review["reviewSha256"] = _review_digest(review)
    write_json(output, review, replace=True)
    return review


def _verify_backup_manifest(path, backup_path, source_fingerprint=None, require_restore=True):
    record = json.loads(Path(path).read_text(encoding="utf-8"))
    payload = verify_signed_record(record)
    backup = Path(backup_path)
    if backup.is_symlink() or not backup.is_file() or digest_bytes(backup.read_bytes()) != payload.get("backupSha256"):
        raise ValueError("Backup file is missing or its SHA-256 changed")
    if source_fingerprint and payload.get("sourceFingerprint") != source_fingerprint:
        raise ValueError("Backup belongs to a different target database")
    if require_restore and payload.get("restoreVerified") is not True:
        raise ValueError("Backup restore verification is required before approval")
    created = parse_utc(payload["createdUtc"])
    if (utc_now() - created).total_seconds() > MAX_BACKUP_AGE_SECONDS:
        raise ValueError("Backup is older than 24 hours; create and verify a fresh backup")
    return record, payload


def create_backup(review_path, output, dsn_env):
    key = approval_key()
    review = read_review(review_path)
    if review["status"] != "ReviewRequired":
        raise ValueError("Only a pending review can be backed up")
    env, identity, fingerprint, migrations = target_state(dsn_env)
    if fingerprint != review["targetFingerprint"]:
        raise ValueError("Backup target differs from reviewed database")
    ensure_base_history(migrations, review["baseMigrationId"], review["observedAppliedMigrations"])
    output = Path(output).absolute()
    manifest_path = Path(str(output) + ".manifest.json")
    if output.exists() or manifest_path.exists():
        raise FileExistsError("Refusing to overwrite backup or manifest")
    output.parent.mkdir(parents=True, exist_ok=True)
    _run_tool("pg_dump", ["--format=custom", "--no-owner", "--no-acl", "--file", output], env)
    if not output.is_file() or output.stat().st_size == 0:
        raise RuntimeError("pg_dump produced an empty backup")
    _run_tool("pg_restore", ["--list", output], env)
    payload = {
        "schemaVersion": 1,
        "backupFileName": output.name,
        "backupSha256": digest_bytes(output.read_bytes()),
        "sourceIdentity": identity,
        "sourceFingerprint": fingerprint,
        "createdUtc": utc_text(),
        "restoreVerified": False,
        "restoreTargetFingerprint": None,
        "restoreVerifiedUtc": None,
    }
    record = sign_record(payload, key)
    write_json(manifest_path, record)
    return {"backup": str(output), "manifest": str(manifest_path), "backupSha256": payload["backupSha256"], "restoreVerified": False}


def verify_backup_restore(manifest_path, backup_path, dsn_env):
    record, payload = _verify_backup_manifest(manifest_path, backup_path, require_restore=False)
    env, identity, fingerprint, _ = target_state(dsn_env)
    validate_restore_target(identity)
    if fingerprint == payload["sourceFingerprint"]:
        raise ValueError("Restore verification target must be different from the source database")
    _run_tool("pg_restore", ["--clean", "--if-exists", "--no-owner", "--no-acl", "--exit-on-error", "--dbname", identity["database"], backup_path], env)
    if _psql(env, "SELECT 1") != "1":
        raise RuntimeError("Restored database health check failed")
    updated = dict(payload)
    updated["restoreVerified"] = True
    updated["restoreTargetFingerprint"] = fingerprint
    updated["restoreVerifiedUtc"] = utc_text()
    signed = sign_record(updated)
    write_json(manifest_path, signed, replace=True)
    return {"restoreVerified": True, "restoreTarget": identity, "backupSha256": payload["backupSha256"]}


def approve_review(review_path, bundle, backup_manifest, backup, output, confirmation, dsn_env, allow_destructive=False, ttl_minutes=APPROVAL_TTL_MINUTES):
    review = read_review(review_path)
    if review["status"] != "ReviewRequired":
        raise ValueError("Review is not awaiting approval")
    info = inspect_bundle(bundle)
    verify_bundle_binding({
        "projectId": info["projectId"], "migrationId": info["migrationId"],
        "bundleSha256": info["bundleSha256"], "sqlSha256": info["sqlSha256"],
        "reviewSha256": review["reviewSha256"], "targetFingerprint": review["targetFingerprint"],
        "baseMigrationId": review["baseMigrationId"],
    }, info, review)
    if confirmation != review.get("approvalChallenge"):
        raise ValueError("Approval phrase does not match the review challenge")
    destructive = any(r["severity"] == "high" for r in review["risks"])
    if destructive and not allow_destructive:
        raise ValueError("High-risk SQL requires the explicit --allow-destructive acknowledgement")
    if ttl_minutes < 1 or ttl_minutes > 60:
        raise ValueError("Approval TTL must be between 1 and 60 minutes")
    env, identity, fingerprint, migrations = target_state(dsn_env)
    if fingerprint != review["targetFingerprint"]:
        raise ValueError("Approval target differs from reviewed database")
    ensure_base_history(migrations, review["baseMigrationId"], review["observedAppliedMigrations"])
    manifest, backup_payload = _verify_backup_manifest(backup_manifest, backup, fingerprint, require_restore=True)
    actor = actor_id()
    now = utc_now()
    payload = {
        "schemaVersion": 1,
        "projectId": info["projectId"],
        "migrationId": info["migrationId"],
        "baseMigrationId": info["baseMigrationId"],
        "bundleSha256": info["bundleSha256"],
        "sqlSha256": info["sqlSha256"],
        "reviewSha256": review["reviewSha256"],
        "targetFingerprint": fingerprint,
        "actorId": actor,
        "approvedUtc": utc_text(now),
        "expiresUtc": utc_text(now + dt.timedelta(minutes=ttl_minutes)),
        "backupSha256": backup_payload["backupSha256"],
        "backupManifestSha256": digest_json(manifest),
    }
    signed = sign_record(payload)
    write_json(output, signed)
    return {"approval": str(output), "actorId": actor, "expiresUtc": payload["expiresUtc"], "bundleSha256": info["bundleSha256"]}


def _build_apply_sql(info, actor, backup_sha):
    body = migration_transaction_body(info["sql"])
    project = sql_literal(info["projectId"])
    migration = sql_literal(info["migrationId"])
    base = sql_literal(info["baseMigrationId"])
    history = "ARRAY[" + ", ".join(map(sql_literal, info["baseHistory"])) + "]::text[]"
    bundle_sha = sql_literal(info["bundleSha256"])
    sql_sha = sql_literal(info["sqlSha256"])
    actor_sql = sql_literal(actor)
    backup_sql = sql_literal(backup_sha)
    preflight = f"""
SELECT pg_advisory_lock(hashtext('businessforge:migration'), hashtext(current_database()));
BEGIN;
DO $bf$
DECLARE latest_migration text; applied_history text[];
BEGIN
    IF to_regclass('public."__EFMigrationsHistory"') IS NULL THEN
        latest_migration := NULL;
        applied_history := ARRAY[]::text[];
    ELSE
        SELECT "MigrationId" INTO latest_migration
        FROM public."__EFMigrationsHistory"
        ORDER BY "MigrationId" DESC LIMIT 1;
        SELECT COALESCE(array_agg("MigrationId"::text ORDER BY "MigrationId"), ARRAY[]::text[])
        INTO applied_history FROM public."__EFMigrationsHistory";
    END IF;
    IF latest_migration IS DISTINCT FROM {base} THEN
        RAISE EXCEPTION 'BF_STALE_BASE expected %, found %', {base}, latest_migration;
    END IF;
    IF applied_history IS DISTINCT FROM {history} THEN
        RAISE EXCEPTION 'BF_STALE_LINEAGE';
    END IF;
    IF to_regclass('public."__EFMigrationsHistory"') IS NOT NULL THEN
        IF EXISTS (SELECT 1 FROM public."__EFMigrationsHistory" WHERE "MigrationId" = {migration}) THEN
            RAISE EXCEPTION 'BF_ALREADY_APPLIED';
        END IF;
    END IF;
END;
$bf$;
CREATE TABLE IF NOT EXISTS {RECEIPT_TABLE} (
    migration_id text PRIMARY KEY,
    project_id text NOT NULL,
    bundle_sha256 char(64) NOT NULL,
    sql_sha256 char(64) NOT NULL,
    base_migration_id text NULL,
    actor_id text NOT NULL,
    backup_sha256 char(64) NOT NULL,
    applied_utc timestamptz NOT NULL DEFAULT now()
);
"""
    receipt = f"""
INSERT INTO {RECEIPT_TABLE}
    (migration_id, project_id, bundle_sha256, sql_sha256, base_migration_id, actor_id, backup_sha256)
VALUES
    ({migration}, {project}, {bundle_sha}, {sql_sha}, {base}, {actor_sql}, {backup_sql});
COMMIT;
SELECT pg_advisory_unlock(hashtext('businessforge:migration'), hashtext(current_database()));
"""
    return preflight + body + receipt


def apply_review(bundle, review_path, approval_path, backup_manifest, backup, dsn_env):
    review = read_review(review_path)
    if review.get("status") != "ReviewRequired":
        raise ValueError("Only a pending ReviewRequired artifact can be applied")
    info = inspect_bundle(bundle)
    record = json.loads(Path(approval_path).read_text(encoding="utf-8"))
    approval = verify_signed_record(record)
    if approval.get("schemaVersion") != 1:
        raise ValueError("Unsupported migration approval schema")
    verify_bundle_binding(approval, info, review)
    if approval.get("actorId") != actor_id():
        raise ValueError("Approval belongs to a different operator")
    env, identity, fingerprint, migrations = target_state(dsn_env)
    if fingerprint != review["targetFingerprint"] or fingerprint != approval["targetFingerprint"]:
        raise ValueError("Apply target differs from the reviewed and approved database")
    if info["migrationId"] in migrations:
        receipt = read_receipt(env, info["migrationId"])
        if receipt_matches(receipt, info):
            return {"status": "AlreadyApplied", "migrationId": info["migrationId"], "bundleSha256": info["bundleSha256"]}
        raise ValueError("Migration is present in EF history but has no matching BusinessForge receipt")
    if parse_utc(approval["expiresUtc"]) <= utc_now():
        raise ValueError("Migration approval has expired")
    ensure_base_history(migrations, review["baseMigrationId"], review["observedAppliedMigrations"])
    manifest, backup_payload = _verify_backup_manifest(backup_manifest, backup, fingerprint, require_restore=True)
    if digest_json(manifest) != approval.get("backupManifestSha256"):
        raise ValueError("Backup manifest differs from the one bound to the approval")
    if backup_payload["backupSha256"] != approval.get("backupSha256"):
        raise ValueError("Backup checksum differs from the one bound to the approval")
    with tempfile.NamedTemporaryFile("w", encoding="utf-8", suffix=".sql", delete=False) as temporary:
        temporary.write(_build_apply_sql(info, approval["actorId"], backup_payload["backupSha256"]))
        temporary_path = Path(temporary.name)
    try:
        try:
            _run_tool("psql", ["-X", "-v", "ON_ERROR_STOP=1", "-f", temporary_path], env)
        except RuntimeError:
            # A concurrent operator may have completed this exact migration while this
            # process waited for the advisory lock. Only a matching receipt is idempotent.
            _, _, _, latest = target_state(dsn_env)
            if info["migrationId"] in latest and receipt_matches(read_receipt(env, info["migrationId"]), info):
                return {"status": "AlreadyApplied", "migrationId": info["migrationId"], "bundleSha256": info["bundleSha256"]}
            raise
    finally:
        temporary_path.unlink(missing_ok=True)
    _, _, _, applied = target_state(dsn_env)
    receipt = read_receipt(env, info["migrationId"])
    if info["migrationId"] not in applied or not receipt_matches(receipt, info):
        raise RuntimeError("Post-apply verification failed: EF history or audit receipt does not match")
    return {"status": "Applied", "migrationId": info["migrationId"], "bundleSha256": info["bundleSha256"], "receipt": receipt}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)

    review = commands.add_parser("review", help="Read-only review of bundle and target migration history")
    review.add_argument("--bundle", type=Path, required=True)
    review.add_argument("--output", type=Path, required=True)
    review.add_argument("--target-dsn-env", default=DEFAULT_TARGET_ENV)

    backup = commands.add_parser("backup", help="Create a custom-format backup for the reviewed target")
    backup.add_argument("--review", type=Path, required=True)
    backup.add_argument("--output", type=Path, required=True)
    backup.add_argument("--target-dsn-env", default=DEFAULT_TARGET_ENV)

    restore = commands.add_parser("restore-verify", help="Restore the backup into a disposable *_restore_test database")
    restore.add_argument("--manifest", type=Path, required=True)
    restore.add_argument("--backup", type=Path, required=True)
    restore.add_argument("--target-dsn-env", default=DEFAULT_RESTORE_ENV)

    approve = commands.add_parser("approve", help="Create a short-lived HMAC-bound operator approval")
    approve.add_argument("--review", type=Path, required=True)
    approve.add_argument("--bundle", type=Path, required=True)
    approve.add_argument("--backup-manifest", type=Path, required=True)
    approve.add_argument("--backup", type=Path, required=True)
    approve.add_argument("--output", type=Path, required=True)
    approve.add_argument("--confirm", required=True)
    approve.add_argument("--allow-destructive", action="store_true")
    approve.add_argument("--ttl-minutes", type=int, default=APPROVAL_TTL_MINUTES)
    approve.add_argument("--target-dsn-env", default=DEFAULT_TARGET_ENV)

    apply = commands.add_parser("apply", help="Explicitly apply the exact approved SQL bundle")
    apply.add_argument("--bundle", type=Path, required=True)
    apply.add_argument("--review", type=Path, required=True)
    apply.add_argument("--approval", type=Path, required=True)
    apply.add_argument("--backup-manifest", type=Path, required=True)
    apply.add_argument("--backup", type=Path, required=True)
    apply.add_argument("--target-dsn-env", default=DEFAULT_TARGET_ENV)

    args = parser.parse_args()
    try:
        if args.command == "review":
            result = create_review(args.bundle, args.output, args.target_dsn_env)
        elif args.command == "backup":
            result = create_backup(args.review, args.output, args.target_dsn_env)
        elif args.command == "restore-verify":
            result = verify_backup_restore(args.manifest, args.backup, args.target_dsn_env)
        elif args.command == "approve":
            result = approve_review(args.review, args.bundle, args.backup_manifest, args.backup,
                                    args.output, args.confirm, args.target_dsn_env,
                                    args.allow_destructive, args.ttl_minutes)
        else:
            result = apply_review(args.bundle, args.review, args.approval, args.backup_manifest,
                                  args.backup, args.target_dsn_env)
        print(json.dumps(result, indent=2, sort_keys=True))
        return 0
    except (OSError, ValueError, RuntimeError, KeyError, json.JSONDecodeError) as error:
        print("Migration safety failed: " + str(error), file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
