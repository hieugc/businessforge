#!/usr/bin/env python3
"""MacbookLocal MCP stdio adapter implementing FactoryToolCommands and the SEP-1865 MCP App UI."""
import hashlib
import hmac
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

from businessforge_cli import apply_snapshot, diff_sources, write_diff_receipt  # noqa: E402
from contracts.git_cli import FactorySession  # noqa: E402
from generate_application import generate as generate_application  # noqa: E402
from project_catalog_cli import list_projects, validate_slug  # noqa: E402

APP_URI = "ui://businessforge/factory.html"
APP_HTML_PATH = Path(__file__).resolve().parent / "app" / "factory.html"
ALLOWLIST = ("describe_project", "run_generation", "review_diff", "apply_reviewed")


class McpToolError(Exception):
    def __init__(self, code: str, message: str):
        super().__init__(message)
        self.code = code


class LocalFactoryService:
    """Scoped, allowlisted MacbookLocal factory adapter (never runs arbitrary shell commands)."""

    def __init__(self, workspace_catalogs: dict[str, Path], output_root: Path, tasks_file: Path | None = None):
        self._catalogs = workspace_catalogs
        self._output_root = output_root.resolve()
        self._tasks_file = tasks_file
        self._jobs: dict[str, dict] = {}
        self._idempotency: dict[tuple[str, str], str] = {}
        self._apply_receipts: dict[tuple[str, str], dict] = {}
        self._seq = 0

    def _catalog_for(self, session: FactorySession) -> Path:
        ws = session.get("workspace_id", "").strip()
        actor = session.get("actor_id", "").strip()
        if not ws or not actor or ws not in self._catalogs:
            raise McpToolError("Forbidden", "Workspace or actor is not authorized for this MCP session")
        return self._catalogs[ws]

    def _task_ids(self) -> list[str]:
        if not self._tasks_file or not self._tasks_file.is_file():
            return []
        data = json.loads(self._tasks_file.read_text(encoding="utf-8"))
        return [item["id"] for item in data.get("tasks", []) if isinstance(item, dict) and "id" in item][:64]

    def describe_project(self, project_id: str, session: FactorySession) -> dict:
        catalog = self._catalog_for(session)
        try:
            slug = validate_slug(project_id)
        except ValueError as error:
            raise McpToolError("InvalidArguments", str(error)) from error
        entries = {item["project"]: item for item in list_projects(catalog)}
        if slug not in entries:
            raise McpToolError("NotFound", f"Project '{slug}' was not found in workspace")
        manifest_path = Path(entries[slug]["path"])
        manifest_sha = hashlib.sha256(manifest_path.read_bytes()).hexdigest()
        return {
            "project": {"workspace_id": session["workspace_id"], "project_id": slug},
            "revision_id": None,
            "manifest_sha256": manifest_sha,
            "entity_count": entries[slug]["entityCount"],
            "task_ids": self._task_ids(),
        }

    def run_generation(self, request: dict, session: FactorySession) -> dict:
        catalog = self._catalog_for(session)
        try:
            slug = validate_slug(request.get("project_id"))
        except ValueError as error:
            raise McpToolError("InvalidArguments", str(error)) from error
        key = str(request.get("idempotency_key", "")).strip()
        expected_sha = str(request.get("manifest_sha256", "")).strip().lower()
        if not key or len(key) > 200 or len(expected_sha) != 64:
            raise McpToolError("InvalidArguments", "Valid idempotency_key and manifest_sha256 are required")

        manifest_path = catalog / f"{slug}.json"
        if not manifest_path.is_file():
            raise McpToolError("NotFound", f"Project '{slug}' was not found in workspace")
        actual_sha = hashlib.sha256(manifest_path.read_bytes()).hexdigest()
        if not hmac.compare_digest(actual_sha, expected_sha):
            raise McpToolError("InvalidArguments", "manifest_sha256 does not match current project manifest")

        fingerprint = hashlib.sha256(json.dumps({
            "project_id": slug,
            "revision_id": request.get("revision_id"),
            "manifest_sha256": actual_sha,
            "profile_id": request.get("profile_id"),
            "profile_version": request.get("profile_version"),
        }, sort_keys=True).encode("utf-8")).hexdigest()

        idem_slot = (session["workspace_id"], key)
        if idem_slot in self._idempotency:
            job = self._jobs[self._idempotency[idem_slot]]
            if job["fingerprint"] != fingerprint:
                raise McpToolError("IdempotencyConflict", "Idempotency key already used for a different request")
            return {"job_id": job["job_id"], "status": job["status"]}

        self._seq += 1
        job_id = f"mcp-job-{self._seq:06d}"
        job_root = self._output_root / session["workspace_id"] / job_id
        candidate_dir = job_root / "candidate"
        previous_dir = job_root / "previous"
        previous_dir.mkdir(parents=True, exist_ok=True)
        generate_application(manifest_path, candidate_dir)
        receipt_path = job_root / "diff-receipt.json"
        diff = write_diff_receipt(previous_dir, candidate_dir, receipt_path)

        self._jobs[job_id] = {
            "job_id": job_id,
            "workspace_id": session["workspace_id"],
            "project_id": slug,
            "status": "Completed",
            "fingerprint": fingerprint,
            "candidate_dir": candidate_dir,
            "previous_dir": previous_dir,
            "receipt_path": receipt_path,
            "diff": diff,
            "base_sha": actual_sha,
        }
        self._idempotency[idem_slot] = job_id
        return {"job_id": job_id, "status": "Completed"}

    def review_diff(self, job_id: str, session: FactorySession) -> dict:
        self._catalog_for(session)
        job = self._jobs.get(job_id)
        if not job or job["workspace_id"] != session["workspace_id"]:
            raise McpToolError("NotFound", "Generation job was not found in workspace")
        diff = diff_sources(job["previous_dir"], job["candidate_dir"])
        return {
            "job_id": job_id,
            "review_sha256": job["diff"]["reviewSha256"],
            "expected_base_sha": job["base_sha"],
            "changes": diff,
        }

    def apply_reviewed(self, job_id: str, review_sha256: str, expected_base_sha: str,
                       idempotency_key: str, session: FactorySession) -> dict:
        self._catalog_for(session)
        job = self._jobs.get(job_id)
        if not job or job["workspace_id"] != session["workspace_id"]:
            raise McpToolError("NotFound", "Generation job was not found in workspace")
        if not hmac.compare_digest(job["diff"]["reviewSha256"], review_sha256 or ""):
            raise McpToolError("MissingReviewedDigest", "review_sha256 does not match the reviewed diff receipt")
        if not hmac.compare_digest(job["base_sha"], expected_base_sha or ""):
            raise McpToolError("MissingReviewedDigest", "expected_base_sha does not match job base")
        key = (session["workspace_id"], idempotency_key.strip())
        if key in self._apply_receipts:
            existing = self._apply_receipts[key]
            if existing["job_id"] != job_id or existing["review_sha256"] != review_sha256:
                raise McpToolError("IdempotencyConflict", "Apply idempotency key mismatch")
            return {"path": existing["path"], "status": "AlreadyApplied"}

        target = self._output_root / session["workspace_id"] / "applied" / f"{job['project_id']}-{job_id}"
        inv_sha = hashlib.sha256((job["candidate_dir"] / "reports/source-inventory.json").read_bytes()).hexdigest()
        applied_path = apply_snapshot(
            job["candidate_dir"], target, inv_sha,
            previous=job["previous_dir"], review=job["receipt_path"], review_sha256=review_sha256,
        )
        self._apply_receipts[key] = {"job_id": job_id, "review_sha256": review_sha256, "path": str(applied_path)}
        return {"path": str(applied_path), "status": "Applied"}


def tool_definitions() -> list[dict]:
    return [
        {
            "name": "describe_project",
            "description": "Return a scoped BusinessForge project descriptor and task IDs.",
            "inputSchema": {
                "type": "object",
                "properties": {"project_id": {"type": "string"}},
                "required": [],
            },
            "_meta": {
                "ui": {"resourceUri": APP_URI},
                "com.google.antigravity/ui": {
                    "entrypoints": [
                        {"type": "aux_pane", "title": "BusinessForge Factory"},
                        {"type": "global", "title": "BusinessForge Factory"},
                    ]
                },
            },
        },
        {
            "name": "run_generation",
            "description": "Idempotently generate a candidate starter for an authorized project.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "project_id": {"type": "string"},
                    "manifest_sha256": {"type": "string"},
                    "idempotency_key": {"type": "string"},
                    "revision_id": {"type": ["string", "null"]},
                },
                "required": ["project_id", "manifest_sha256", "idempotency_key"],
            },
            "_meta": {"ui": {"resourceUri": APP_URI}},
        },
        {
            "name": "review_diff",
            "description": "Inspect the verified diff receipt for a generated candidate.",
            "inputSchema": {
                "type": "object",
                "properties": {"job_id": {"type": "string"}},
                "required": ["job_id"],
            },
            "_meta": {"ui": {"visibility": ["app"]}},
        },
        {
            "name": "apply_reviewed",
            "description": "Apply a reviewed generation candidate to an isolated local target.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "job_id": {"type": "string"},
                    "review_sha256": {"type": "string"},
                    "expected_base_sha": {"type": "string"},
                    "idempotency_key": {"type": "string"},
                },
                "required": ["job_id", "review_sha256", "expected_base_sha", "idempotency_key"],
            },
        },
    ]


def handle_rpc(message: dict, service: LocalFactoryService, session: FactorySession) -> dict | None:
    method = message.get("method")
    req_id = message.get("id")
    params = message.get("params") or {}
    if method == "notifications/initialized":
        return None
    if method == "initialize":
        result = {
            "protocolVersion": "2024-11-05",
            "capabilities": {"tools": {}, "resources": {}},
            "serverInfo": {"name": "businessforge-factory", "version": "1.0.0"},
        }
    elif method == "tools/list":
        result = {"tools": tool_definitions()}
    elif method == "resources/list":
        result = {"resources": [{
            "uri": APP_URI,
            "name": "BusinessForge Factory UI",
            "mimeType": "text/html;profile=mcp-app",
        }]}
    elif method == "resources/read":
        if params.get("uri") != APP_URI:
            return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32602, "message": "Unknown resource URI"}}
        html = APP_HTML_PATH.read_text(encoding="utf-8")
        result = {"contents": [{"uri": APP_URI, "mimeType": "text/html;profile=mcp-app",
                                "text": html, "_meta": {"ui": {"prefersBorder": False}}}]}
    elif method == "tools/call":
        name = params.get("name")
        args = params.get("arguments") or {}
        if name not in ALLOWLIST:
            return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32601, "message": f"Disallowed tool: {name}"}}
        try:
            if name == "describe_project":
                project_id = args.get("project_id") or next(iter(list_projects(service._catalog_for(session))), {}).get("project", "crm")
                payload = service.describe_project(project_id, session)
            elif name == "run_generation":
                payload = service.run_generation(args, session)
            elif name == "review_diff":
                payload = service.review_diff(args.get("job_id", ""), session)
            else:
                payload = service.apply_reviewed(
                    args.get("job_id", ""), args.get("review_sha256", ""),
                    args.get("expected_base_sha", ""), args.get("idempotency_key", ""), session)
            result = {
                "content": [{"type": "text", "text": json.dumps(payload, indent=2)}],
                "structuredContent": payload,
            }
        except McpToolError as error:
            result = {
                "isError": True,
                "content": [{"type": "text", "text": f"{error.code}: {error}"}],
                "structuredContent": {"code": error.code, "message": str(error)},
            }
    else:
        return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32601, "message": f"Method not found: {method}"}}
    return {"jsonrpc": "2.0", "id": req_id, "result": result}


def main() -> None:
    session: FactorySession = {"workspace_id": "local", "actor_id": "macbook-operator"}
    service = LocalFactoryService(
        {"local": ROOT / "business/projects"},
        ROOT / ".businessforge/mcp-output",
        ROOT / "tasks/tasks.json",
    )
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        response = handle_rpc(json.loads(line), service, session)
        if response is not None:
            sys.stdout.write(json.dumps(response) + "\n")
            sys.stdout.flush()


if __name__ == "__main__":
    main()
