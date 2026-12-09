"""Smoke-test a *disposable* Control API with a built-in sample and the starter worker.

The account is passed through the environment. Never run this against a shared
workspace: the smoke deliberately enqueues a real, authenticated generation job.
"""
import hashlib
import io
import json
import os
import sys
import time
import uuid
import zipfile
from urllib.error import HTTPError
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener


class NoRedirects(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def local_base(raw_url):
    parts = urlsplit(raw_url)
    if (parts.scheme != "http" or parts.hostname != "127.0.0.1"
            or parts.username or parts.password or parts.path not in ("", "/")
            or parts.query or parts.fragment or not parts.port):
        raise ValueError("Use the isolated http://127.0.0.1:<port> Control API")
    return f"http://127.0.0.1:{parts.port}"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify_archive(data, declared_digest, project, job):
    require(hashlib.sha256(data).hexdigest() == declared_digest.lower(),
            "Starter archive digest mismatch")
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        members = archive.namelist()
        names = set(members)
        require(len(names) == len(members), "Starter archive includes duplicate paths")
        require("App.slnx" in names and any(n.endswith("/package-lock.json") for n in names),
                "Starter archive is missing the solution or frontend lockfile")
        require(archive.testzip() is None, "Starter archive CRC mismatch")
        result = json.loads(archive.read("reports/generation-result.json"))
        plan = json.loads(archive.read("generation-plan.json"))
        test_report = json.loads(archive.read("reports/test-report.json"))
        inventory = json.loads(archive.read("reports/source-inventory.json"))
        require(inventory["version"] == 1 and set(inventory["files"]) == names - {"reports/source-inventory.json"},
                "Starter inventory does not cover archived files exactly")
        for path, sha in inventory["files"].items():
            require(hashlib.sha256(archive.read(path)).hexdigest() == sha,
                    f"Starter inventory digest mismatch: {path}")
        require(hashlib.sha256(archive.read("toolchain.lock")).hexdigest() == job["toolchainSha256"],
                "Starter toolchain does not match the pinned job")
    require(result.get("projectId") == project, "Starter archive is not for the requested sample")
    require(result.get("status") == "StarterVerified" and result.get("releaseBuild") == "Passed",
            "Starter did not pass Release build")
    require(result.get("architectureConformance") == "Passed",
            "Starter architecture conformance did not pass")
    require(hashlib.sha256(plan["canonicalJson"].encode()).hexdigest() == plan["digest"]
            and json.loads(plan["canonicalJson"]) == plan["plan"]
            and result["planDigest"] == plan["digest"], "Starter plan receipt does not match")
    require(plan["plan"]["profileDigest"] == job["architectureProfileSha256"]
            and result["profileId"] == job["architectureProfileId"]
            and result["profileVersion"] == job["architectureProfileVersion"]
            and result["toolchainDigest"] == job["toolchainSha256"], "Starter pin mismatch")
    require(test_report["status"] == result["tests"] and result["tests"] in ("Passed", "NotRun")
            and result["productionReady"] is False, "Starter artifact incorrectly claims release readiness")
    return result


def main():
    base = local_base(os.environ["BF_SMOKE_URL"])
    user = os.environ["BF_SMOKE_USERNAME"]
    password = os.environ["BF_SMOKE_PASSWORD"]
    project = os.environ.get("BF_SMOKE_PROJECT", "crm")
    require(project in {"crm", "hrm", "inventory"}, "Choose crm, hrm or inventory")
    opener = build_opener(NoRedirects())

    def call(path, *, token=None, payload=None, extra=None, raw=False):
        headers = dict(extra or {})
        if token is not None:
            headers["Authorization"] = f"Bearer {token}"
        if payload is not None:
            headers["Content-Type"] = "application/json"
        data = None if payload is None else json.dumps(payload).encode()
        try:
            with opener.open(Request(base + path, data, headers), timeout=15) as response:
                if raw:
                    limit = 128 * 1024 * 1024
                    content = response.read(limit + 1)
                    require(len(content) <= limit, "Starter ZIP exceeds the smoke download limit")
                    return response.status, content
                return response.status, json.load(response)
        except HTTPError as error:
            raise ValueError(f"HTTP {error.code} on {path}") from None

    status, login = call("/api/auth/login", payload={"username": user, "password": password})
    require(status == 200 and login.get("token"), "Demo login failed")
    token = login["token"]
    _, projects = call("/api/projects", token=token)
    require(any(p["id"] == project for p in projects), f"{project} sample is not in this workspace")
    project_path = f"/api/projects/{project}"
    _, manifest = call(f"{project_path}/manifest", token=token)
    require(manifest.get("projectId") == project, "Sample manifest is unavailable")
    enqueue_path = f"{project_path}/generation-jobs"
    payload = {"manifestVersion": manifest["schemaVersion"], "manifestSha256": manifest["digest"]}
    enqueue_headers = {"Idempotency-Key": str(uuid.uuid4())}
    status, job = call(enqueue_path, token=token, payload=payload, extra=enqueue_headers)
    require(status == 202 and job.get("projectId") == project, "Starter job was not accepted")
    status, replay = call(enqueue_path, token=token, payload=payload, extra=enqueue_headers)
    require(status == 200 and replay.get("id") == job.get("id"), "Enqueue replay did not reuse the same job")
    job_path = f"/api/generation-jobs/{uuid.UUID(job['id'])}"
    deadline = time.monotonic() + 240
    while time.monotonic() < deadline:
        _, job = call(job_path, token=token)
        if job["status"] not in ("Queued", "Pending", "Running"):
            break
        time.sleep(2)
    require(job["status"] == "Completed", f"Starter worker status: {job['status']}")
    artifact = next((a for a in job["artifactRefs"] if a["kind"] == "starter-source"), None)
    require(artifact is not None, "Worker did not publish a starter-source artifact")
    status, data = call(f"{job_path}/artifacts/{uuid.UUID(artifact['id'])}/content", token=token, raw=True)
    require(status == 200 and len(data) == artifact["sizeBytes"], "Starter artifact size mismatch")
    require(artifact["relativePath"] == f"attempt-{job['attemptCount']:06d}/generated-source.zip",
            "Starter artifact is not fenced by the completing attempt")
    result = verify_archive(data, artifact["sha256"], project, job)
    manifest_ref = next(a for a in job["artifactRefs"] if a["kind"] == "manifest")
    status, pinned_manifest = call(f"{job_path}/artifacts/{uuid.UUID(manifest_ref['id'])}/content",
                                   token=token, raw=True)
    require(status == 200 and hashlib.sha256(pinned_manifest).hexdigest()
            == manifest_ref["sha256"] == job["manifestSha256"] == manifest["digest"],
            "Pinned manifest differs from queued and downloaded bytes")
    try:
        call(f"{job_path}/artifacts/{uuid.UUID(artifact['id'])}/content", raw=True)
    except ValueError as error:
        require(str(error).startswith("HTTP 401 "), "Anonymous artifact read did not require authorization")
    else:
        raise ValueError("Anonymous starter archive was exposed")
    if os.environ.get("BF_SMOKE_FOREIGN_USERNAME"):
        _, foreign = call("/api/auth/login", payload={
            "username": os.environ["BF_SMOKE_FOREIGN_USERNAME"],
            "password": os.environ["BF_SMOKE_FOREIGN_PASSWORD"],
        })
        try:
            call(f"{job_path}/artifacts/{uuid.UUID(artifact['id'])}/content", token=foreign["token"], raw=True)
        except ValueError as error:
            require(str(error).startswith("HTTP 404 "), "Foreign workspace artifact read did not return 404")
        else:
            raise ValueError("Cross-workspace starter archive was exposed")
    print(json.dumps({"job": "Completed", "project": project, "idempotencyReplay": "Passed", "zipSha256": artifact["sha256"],
                      "releaseBuild": result["releaseBuild"], "tests": result["tests"],
                      "productionReady": result["productionReady"]}))


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, zipfile.BadZipFile) as error:
        print(f"Starter worker smoke failed: {error}", file=sys.stderr)
        raise SystemExit(1) from None
