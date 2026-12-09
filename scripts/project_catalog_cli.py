"""Local BusinessForge project catalog and read-only checkout analysis."""
import hashlib
import hmac
import json
import os
import re
from pathlib import Path

from ef_metadata_import import analyze_ef_metadata
from repository_import import analyze_openapi, detect_metadata
from typescript_import import analyze_typescript


SLUG = re.compile(r"\A[a-z][a-z0-9_]{0,62}\Z")


def validate_slug(value):
    if not isinstance(value, str) or not SLUG.fullmatch(value):
        raise ValueError("Project slug must match [a-z][a-z0-9_]{0,62}")
    return value


def create_project_manifest(root, slug, name, description=""):
    slug = validate_slug(slug)
    name = (name or "").strip()
    description = (description or "").strip()
    if len(name) < 2 or len(name) > 80 or any(ord(c) < 32 for c in name):
        raise ValueError("Project name must contain 2–80 printable characters")
    if len(description) > 500:
        raise ValueError("Project description cannot exceed 500 characters")
    root = Path(root).resolve()
    root.mkdir(parents=True, exist_ok=True)
    target = root / (slug + ".json")
    if target.exists() or target.is_symlink():
        raise FileExistsError("Project manifest already exists: " + str(target))
    manifest = {
        "schemaVersion": "1.0", "project": slug, "name": name, "description": description,
        "types": [], "entities": [], "relationships": [],
        "features": [], "workflows": [], "rules": [], "permissions": []
    }
    data = (json.dumps(manifest, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    flags = os.O_WRONLY | os.O_CREAT | os.O_EXCL
    descriptor = os.open(target, flags, 0o600)
    with os.fdopen(descriptor, "wb") as stream:
        stream.write(data)
    return target


def read_manifest_for_import(source):
    source = Path(source)
    if source.is_symlink() or not source.is_file():
        raise ValueError("Import source must be a regular manifest file")
    with source.open("rb") as stream:
        raw = stream.read(4 * 1024 * 1024 + 1)
    if len(raw) > 4 * 1024 * 1024:
        raise ValueError("Manifest exceeds the 4 MiB import limit")
    try:
        manifest = json.loads(raw.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        raise ValueError("Import source is not valid UTF-8 JSON") from error
    if not isinstance(manifest, dict) or manifest.get("schemaVersion") != "1.0":
        raise ValueError("Unsupported manifest schema version")
    slug = validate_slug(manifest.get("project"))
    if not isinstance(manifest.get("entities"), list):
        raise ValueError("Manifest entities must be an array")
    return raw, slug, manifest


def import_manifest(source, root, *, expected_sha256=None):
    raw, slug, _ = read_manifest_for_import(source)
    if expected_sha256 is not None and not hmac.compare_digest(
            hashlib.sha256(raw).hexdigest(), expected_sha256):
        raise ValueError("Reviewed manifest changed before apply")
    return save_import_bytes(root, slug, raw)


def save_import_bytes(root, slug, raw):
    root = Path(root).resolve()
    root.mkdir(parents=True, exist_ok=True)
    target = root / (slug + ".json")
    if target.exists() or target.is_symlink():
        raise FileExistsError("Project manifest already exists: " + str(target))
    descriptor = os.open(target, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    try:
        with os.fdopen(descriptor, "wb") as stream:
            stream.write(raw)
    except Exception:
        target.unlink(missing_ok=True)
        raise
    return target


def inspect_checkout(source, root, candidate, apply_sha256=None, *, metadata_slug=None, openapi_relative=None,
                     typescript_relative=None, ef_metadata_relative=None):
    source = Path(source)
    if source.is_symlink() or not source.is_dir():
        raise ValueError("Checkout source must be a real directory")
    source = source.resolve(strict=True)
    if not (source / ".git").exists():
        raise ValueError("Checkout source must have a local Git working tree")
    candidate = Path(candidate)
    if candidate.is_absolute() or not candidate.parts or ".." in candidate.parts or candidate.suffix != ".json":
        raise ValueError("Select a relative manifest JSON path within the checkout")
    manifest_path = source
    for part in candidate.parts:
        manifest_path /= part
        if manifest_path.is_symlink():
            raise ValueError("Symbolic links are not allowed in checkout manifest paths")
    root = Path(root).resolve()
    if root.is_relative_to(source):
        raise ValueError("Choose a separate project catalog; the source checkout stays read-only")
    explicit = (openapi_relative, typescript_relative, ef_metadata_relative)
    if sum(item is not None for item in explicit) > 1:
        raise ValueError("Choose exactly one metadata source")
    if any(item is not None for item in explicit) or (
            metadata_slug is not None and not manifest_path.exists()):
        return inspect_repository_metadata(source, root, validate_slug(metadata_slug), openapi_relative,
                                           apply_sha256, typescript_relative=typescript_relative,
                                           ef_metadata_relative=ef_metadata_relative)
    raw, slug, manifest = read_manifest_for_import(manifest_path)
    digest = hashlib.sha256(raw).hexdigest()
    target = root / (slug + ".json")
    if apply_sha256 is not None:
        if not re.fullmatch(r"[0-9a-f]{64}", apply_sha256):
            raise ValueError("Expected manifest SHA-256 is invalid")
        target = import_manifest(manifest_path, root, expected_sha256=apply_sha256)
        status = "Imported"
    else:
        status = "Conflict" if target.exists() or target.is_symlink() else "Preview"
    return {"status": status, "source": candidate.as_posix(), "project": slug,
            "entityCount": len(manifest["entities"]), "manifestSha256": digest, "path": str(target)}


def inspect_repository_metadata(source, root, slug, openapi_relative, apply_sha256, *, typescript_relative=None, ef_metadata_relative=None):
    detected, truncated = detect_metadata(source)
    candidates = detected["openApi"]
    if all(path is None for path in (openapi_relative, typescript_relative, ef_metadata_relative)) and (
            truncated or len(candidates) != 1):
        if apply_sha256 is not None:
            raise ValueError("Specify one supported metadata file before applying metadata import")
        return {"status": "MetadataSelectionRequired", "detected": detected, "scanTruncated": truncated,
                "diagnostic": "Select --openapi-relative, --typescript-relative or --ef-metadata-relative"}
    if ef_metadata_relative is not None:
        kind = "EF Core"
        review = analyze_ef_metadata(source, ef_metadata_relative, slug)
    elif typescript_relative is not None:
        kind = "TypeScript"
        review = analyze_typescript(source, typescript_relative, slug)
    else:
        kind = "OpenAPI"
        review = analyze_openapi(source, openapi_relative or candidates[0], slug)
    raw = (json.dumps(review, ensure_ascii=False, sort_keys=True, separators=(",", ":")) + "\n").encode("utf-8")
    digest = hashlib.sha256(raw).hexdigest()
    target = root / (slug + ".json")
    status = ("Conflict" if target.exists() or target.is_symlink() else "MetadataPreview")
    if not review["manifest"]["entities"]:
        status = "NoSupportedEntities"
    if apply_sha256 is not None:
        if not re.fullmatch(r"[0-9a-f]{64}", apply_sha256) or not hmac.compare_digest(digest, apply_sha256):
            raise ValueError(f"Reviewed {kind} projection changed before apply")
        if not review["manifest"]["entities"]:
            raise ValueError("No supported entity can be imported")
        manifest = (json.dumps(review["manifest"], ensure_ascii=False, indent=2) + "\n").encode("utf-8")
        target = save_import_bytes(root, slug, manifest)
        status = "Imported"
    return {**review, "status": status, "reviewSha256": digest, "detected": detected,
            "scanTruncated": truncated, "path": str(target)}


def list_projects(root):
    root = Path(root).resolve()
    if not root.exists():
        return []
    results = []
    for path in sorted(root.glob("*.json"), key=lambda item: item.stem):
        if path.is_symlink() or not path.is_file():
            raise ValueError("Project catalog contains an unsafe file: " + path.name)
        manifest = json.loads(path.read_text(encoding="utf-8"))
        slug = validate_slug(manifest.get("project"))
        if slug != path.stem:
            raise ValueError("Manifest filename does not match project slug: " + path.name)
        results.append({"project":slug,"description":manifest.get("description",""),
                        "entityCount":len(manifest.get("entities",[])),"path":str(path)})
    return results
