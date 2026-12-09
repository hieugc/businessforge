"""Local BusinessForge project catalog and read-only checkout analysis."""
import hashlib
import hmac
import json
import os
import re
import tempfile
from pathlib import Path
from typing import cast

from contracts.git_cli import CheckoutImportRequest, ImportReview, ProjectPath, ProjectSummary

from ef_metadata_import import analyze_ef_metadata
from repository_import import analyze_openapi, detect_metadata
from typescript_import import analyze_typescript


SLUG = re.compile(r"\A[a-z][a-z0-9_]{0,62}\Z")
SHA256 = re.compile(r"[0-9a-f]{64}")


def validate_slug(value):
    if not isinstance(value, str) or not SLUG.fullmatch(value):
        raise ValueError("Project slug must match [a-z][a-z0-9_]{0,62}")
    return value


def validate_project_text(name: str, description: str) -> tuple[str, str]:
    if not isinstance(name, str) or not isinstance(description, str):
        raise ValueError("Project name and description must be strings")
    name, description = name.strip(), description.strip()
    if len(name) < 2 or len(name) > 80 or not name.isprintable():
        raise ValueError("Project name must contain 2–80 printable characters")
    if len(description) > 500:
        raise ValueError("Project description cannot exceed 500 characters")
    return name, description


def create_project_manifest(root, slug, name, description=""):
    slug = validate_slug(slug)
    name, description = validate_project_text(name, description)
    manifest = {
        "schemaVersion": "1.0", "project": slug, "name": name, "description": description,
        "types": [], "entities": [], "relationships": [],
        "features": [], "workflows": [], "rules": [], "permissions": []
    }
    data = (json.dumps(manifest, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    return save_import_bytes(root, slug, data)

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
    except (UnicodeDecodeError, json.JSONDecodeError, RecursionError) as error:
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
    root = catalog_root(root, create=True)
    target = root / (validate_slug(slug) + ".json")
    if target.exists() or target.is_symlink():
        raise FileExistsError("Project manifest already exists: " + str(target))
    temporary = None
    try:
        with tempfile.NamedTemporaryFile(dir=root, prefix=".manifest-", delete=False) as stream:
            temporary = Path(stream.name)
            stream.write(raw)
            stream.flush()
            os.fsync(stream.fileno())
        # Publish complete bytes, atomically and exclusively. A competing writer may win;
        # never remove or overwrite its output, and never leave a partial final manifest.
        os.link(temporary, target)
    except FileExistsError:
        raise FileExistsError("Project manifest already exists: " + str(target)) from None
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)
    return target


def catalog_root(root, *, create=False):
    root = Path(root)
    if root.is_symlink():
        raise ValueError("Project catalog root must not be a symbolic link")
    root = root.resolve()
    if create:
        root.mkdir(parents=True, exist_ok=True)
    if root.exists() and not root.is_dir():
        raise ValueError("Project catalog root must be a directory")
    return root


def inspect_checkout(source, root, candidate, apply_sha256=None, *, metadata_slug=None, openapi_relative=None,
                     typescript_relative=None, ef_metadata_relative=None):
    source = Path(source)
    if source.is_symlink() or not source.is_dir():
        raise ValueError("Checkout source must be a real directory")
    source = source.resolve(strict=True)
    git_marker = source / ".git"
    if git_marker.is_symlink() or not (git_marker.is_dir() or git_marker.is_file()):
        raise ValueError("Checkout source must have a local Git working tree")
    candidate = Path(candidate)
    if candidate.is_absolute() or not candidate.parts or {"..", ".git"}.intersection(candidate.parts) or candidate.suffix != ".json":
        raise ValueError("Select a relative manifest JSON path within the checkout")
    manifest_path = source
    for part in candidate.parts:
        manifest_path /= part
        if manifest_path.is_symlink():
            raise ValueError("Symbolic links are not allowed in checkout manifest paths")
    root = catalog_root(root)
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
        if not isinstance(apply_sha256, str) or not SHA256.fullmatch(apply_sha256):
            raise ValueError("Expected manifest SHA-256 is invalid")
        if not hmac.compare_digest(digest, apply_sha256):
            raise ValueError("Reviewed manifest changed before apply")
        target = save_import_bytes(root, slug, raw)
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
        if not isinstance(apply_sha256, str) or not SHA256.fullmatch(apply_sha256) or not hmac.compare_digest(digest, apply_sha256):
            raise ValueError(f"Reviewed {kind} projection changed before apply")
        if not review["manifest"]["entities"]:
            raise ValueError("No supported entity can be imported")
        manifest = (json.dumps(review["manifest"], ensure_ascii=False, indent=2) + "\n").encode("utf-8")
        target = save_import_bytes(root, slug, manifest)
        status = "Imported"
    return {**review, "status": status, "reviewSha256": digest, "detected": detected,
            "scanTruncated": truncated, "path": str(target)}


def list_projects(root):
    root = catalog_root(root)
    if not root.exists():
        return []
    results = []
    for path in sorted(root.glob("*.json"), key=lambda item: item.stem):
        if path.is_symlink() or not path.is_file():
            raise ValueError("Project catalog contains an unsafe file: " + path.name)
        _, slug, manifest = read_manifest_for_import(path)
        if slug != path.stem:
            raise ValueError("Manifest filename does not match project slug: " + path.name)
        description = manifest.get("description", "")
        if not isinstance(description, str):
            raise ValueError("Manifest description must be a string: " + path.name)
        results.append({"project": slug, "description": description,
                        "entityCount": len(manifest["entities"]), "path": str(path)})
    return results


class LocalProjectCatalog:
    """Local implementation of ProjectCatalogCommands for the normal CLI."""

    def list_projects(self, root: Path) -> list[ProjectSummary]:
        return list_projects(root)

    def create_project(self, root: Path, slug: str, name: str, description: str = "") -> ProjectPath:
        return {"path": str(create_project_manifest(root, slug, name, description))}

    def import_manifest(self, source: Path, root: Path) -> ProjectPath:
        return {"path": str(import_manifest(source, root))}

    def inspect_checkout(self, request: CheckoutImportRequest) -> ImportReview:
        reviewed = request.reviewed_sha256
        if reviewed is not None and (not isinstance(reviewed, str) or not SHA256.fullmatch(reviewed)):
            raise ValueError("Reviewed SHA-256 must have 64 lowercase hexadecimal characters")
        options = {}
        if request.metadata is not None:
            name = {"openapi": "openapi_relative", "typescript": "typescript_relative",
                    "ef-metadata": "ef_metadata_relative"}.get(request.metadata.kind)
            if name is None:
                raise ValueError("Unsupported project metadata selection")
            options[name] = request.metadata.relative_path
        return cast(ImportReview, inspect_checkout(
            request.source, request.catalog_root, request.manifest_relative, reviewed,
            metadata_slug=request.metadata_slug, **options))


class LoopbackProjectCatalog:
    """Opt-in Control API list/create adapter; there is no local or remote fallback."""

    _origin = re.compile(r"http://127\.0\.0\.1:([1-9][0-9]{0,4})/?")
    _project_id = re.compile(r"[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?")

    def __init__(self, origin: str, session_token: str | None):
        match = self._origin.fullmatch(origin)
        if not match or int(match[1]) > 65535:
            raise ValueError("Use a trusted http://127.0.0.1:<port> Control API")
        if not session_token or not re.fullmatch(r"[A-Za-z0-9_.~+/=-]{1,8192}", session_token):
            raise ValueError("Set BF_CONTROL_API_TOKEN to an existing valid Control API session token")
        self.port = int(match[1])
        self._session_token = session_token

    def _request(self, method: str, payload: dict | None = None):
        from http.client import HTTPConnection, HTTPException

        headers = {"Accept": "application/json", "Authorization": "Bearer " + self._session_token}
        body = None
        if payload is not None:
            headers["Content-Type"] = "application/json"
            body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        connection = HTTPConnection("127.0.0.1", self.port, timeout=10)
        expected = 201 if method == "POST" else 200
        try:
            connection.request(method, "/api/projects", body=body, headers=headers)
            with connection.getresponse() as response:
                if response.status == 409:
                    raise FileExistsError("Project already exists in this Control API workspace")
                if response.status != expected:
                    raise ValueError(f"Control API catalog request rejected (HTTP {response.status}); no retry")
                raw = response.read(4 * 1024 * 1024 + 1)
                if len(raw) > 4 * 1024 * 1024:
                    raise ValueError("Control API catalog response exceeds 4 MiB")
                try:
                    return json.loads(raw.decode("utf-8"))
                except (UnicodeDecodeError, json.JSONDecodeError, RecursionError):
                    raise ValueError("Invalid Control API catalog response") from None
        except FileExistsError:
            raise
        except (OSError, HTTPException):
            detail = "; check projects list before retrying creation" if method == "POST" else ""
            raise RuntimeError("Control API catalog request did not complete" + detail) from None
        finally:
            connection.close()

    def _summary(self, value) -> ProjectSummary:
        if (not isinstance(value, dict) or not isinstance(value.get("id"), str) or
                not self._project_id.fullmatch(value["id"]) or not isinstance(value.get("description"), str) or
                type(value.get("entityCount")) is not int or value["entityCount"] < 0):
            raise ValueError("Invalid Control API project summary")
        project_id = value["id"]
        return {"project": project_id, "description": value["description"],
                "entityCount": value["entityCount"], "path": "/api/projects/" + project_id}

    def list_projects(self, root: Path) -> list[ProjectSummary]:
        response = self._request("GET")
        if not isinstance(response, list):
            raise ValueError("Invalid Control API project catalog")
        return [self._summary(value) for value in response]

    def create_project(self, root: Path, slug: str, name: str, description: str = "") -> ProjectPath:
        if not isinstance(slug, str) or not self._project_id.fullmatch(slug):
            raise ValueError("Control API slug must use lowercase letters, digits and optional internal hyphens")
        name, description = validate_project_text(name, description)
        response = self._summary(self._request("POST", {"slug": slug, "name": name, "description": description}))
        if response["project"] != slug:
            raise ValueError("Unexpected Control API project response; check projects list before retrying creation")
        return {"path": response["path"]}

    def import_manifest(self, source: Path, root: Path) -> ProjectPath:
        raise ValueError("Project import is local-only")

    def inspect_checkout(self, request: CheckoutImportRequest) -> ImportReview:
        raise ValueError("Checkout preview/apply is local-only")
