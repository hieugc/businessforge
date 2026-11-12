import json
import os
import shutil
import socket
import subprocess
import tempfile
import time
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]


def request(base_url, path, method="GET", payload=None):
    data = json.dumps(payload).encode("utf-8") if payload is not None else None
    headers = {"Content-Type": "application/json"} if data is not None else {}
    req = Request(base_url + path, data=data, headers=headers, method=method)
    try:
        with urlopen(req, timeout=3) as response:
            body = response.read()
            return response.status, json.loads(body) if body else None
    except HTTPError as error:
        body = error.read()
        return error.code, json.loads(body) if body else None


def main():
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        port = listener.getsockname()[1]

    with tempfile.TemporaryDirectory(prefix="businessforge-api-") as temp:
        workspace = Path(temp)
        (workspace / "business").mkdir()
        shutil.copytree(ROOT / "business" / "projects", workspace / "business" / "projects")

        base_url = f"http://127.0.0.1:{port}"
        environment = os.environ.copy()
        environment["BUSINESSFORGE_ROOT"] = str(workspace)
        log_path = workspace / "api.log"
        project = ROOT / "src" / "BusinessForge.ControlApi" / "BusinessForge.ControlApi.csproj"

        with log_path.open("w", encoding="utf-8") as log:
            process = subprocess.Popen(
                [
                    "dotnet", "run", "--project", str(project),
                    "--no-build", "--no-launch-profile",
                    "--urls", base_url,
                ],
                cwd=ROOT,
                env=environment,
                stdout=log,
                stderr=subprocess.STDOUT,
                text=True,
            )
            try:
                for _ in range(40):
                    if process.poll() is not None:
                        raise RuntimeError(
                            f"Control API exited early. Log: {log_path.read_text(encoding='utf-8')}"
                        )
                    try:
                        status, health = request(base_url, "/health")
                        if status == 200 and health["status"] == "ok":
                            break
                    except (URLError, TimeoutError):
                        time.sleep(0.25)
                else:
                    raise RuntimeError(
                        f"Control API did not become healthy. Log: {log_path.read_text(encoding='utf-8')}"
                    )

                status, projects = request(base_url, "/api/projects")
                assert status == 200
                actual_ids = [item["id"] for item in projects]
                actual_set = set(actual_ids)
                expected_seed_ids = {"crm", "hrm", "inventory"}

                missing = expected_seed_ids - actual_set
                assert not missing, (
                    f"Missing seed projects: {sorted(missing)}; "
                    f"actual projects: {sorted(actual_set)}"
                )
                assert len(actual_ids) == len(actual_set), (
                    f"Duplicate project IDs: {actual_ids}"
                )
                assert next(item for item in projects if item["id"] == "crm")["file"] == "crm.json"

                status, created = request(
                    base_url,
                    "/api/projects",
                    "POST",
                    {
                        "slug": "smoke-project",
                        "name": "Smoke Project",
                        "description": "Registry integration test",
                    },
                )
                assert status == 201, (status, created)
                assert created["id"] == "smoke-project"
                assert created["file"] == "smoke-project.json"

                status, duplicate = request(
                    base_url,
                    "/api/projects",
                    "POST",
                    {"slug": "smoke-project", "name": "Duplicate Project"},
                )
                assert status == 409, (status, duplicate)

                status, default_settings = request(
                    base_url, "/api/projects/smoke-project/settings"
                )
                assert status == 200
                assert default_settings == {
                    "databaseProvider": "PostgreSQL",
                    "buildConfiguration": "Debug",
                    "generateBackend": True,
                    "generateFrontend": True,
                }

                status, updated_settings = request(
                    base_url,
                    "/api/projects/smoke-project/settings",
                    "PUT",
                    {
                        "databaseProvider": "SQLite",
                        "buildConfiguration": "Release",
                        "generateBackend": False,
                        "generateFrontend": True,
                    },
                )
                assert status == 200
                assert updated_settings["databaseProvider"] == "SQLite"
                assert updated_settings["buildConfiguration"] == "Release"
                assert updated_settings["generateBackend"] is False

                status, crm_settings = request(base_url, "/api/projects/crm/settings")
                assert status == 200
                assert crm_settings["databaseProvider"] == "PostgreSQL"
                assert crm_settings["buildConfiguration"] == "Debug"

                status, invalid = request(
                    base_url,
                    "/api/projects",
                    "POST",
                    {"slug": "../escape", "name": "Invalid Project"},
                )
                assert status == 400, (status, invalid)

                status, invalid_settings = request(
                    base_url,
                    "/api/projects/smoke-project/settings",
                    "PUT",
                    {
                        "databaseProvider": "UnknownDatabase",
                        "buildConfiguration": "Debug",
                        "generateBackend": True,
                        "generateFrontend": True,
                    },
                )
                assert status == 400, (status, invalid_settings)

                assert (workspace / "business" / "projects" / "smoke-project.json").is_file()
                assert (workspace / ".businessforge" / "projects.json").is_file()
                assert (
                    workspace / ".businessforge" / "project-settings" / "smoke-project.json"
                ).is_file()
                assert not (workspace / "business" / "escape.json").exists()

                print("Project Registry API smoke tests passed.")
            finally:
                process.terminate()
                try:
                    process.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait(timeout=3)


if __name__ == "__main__":
    main()
