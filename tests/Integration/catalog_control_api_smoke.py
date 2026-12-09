#!/usr/bin/env python3
"""C-01: exercise the normal CLI against an isolated real Control API catalog."""
import json
import os
import shutil
import socket
import subprocess
import sys
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
from tests.E2E.api_smoke import request


def main():
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        origin = f"http://127.0.0.1:{listener.getsockname()[1]}"
    with tempfile.TemporaryDirectory(prefix="bf-catalog-control-api-") as temp:
        workspace = Path(temp).resolve()
        sample = workspace / "business/projects"
        sample.parent.mkdir()
        shutil.copytree(ROOT / "business/projects", sample)
        user = "catalog-smoke-admin"
        password = "IsolatedOnly-" + os.urandom(12).hex() + "Aa1!"
        env = os.environ.copy()
        env.pop("ConnectionStrings__Metadata", None)
        env.pop("BF_CONTROL_API_TOKEN", None)
        env.update(BUSINESSFORGE_ROOT=str(workspace), JWT_SECRET=os.urandom(40).hex(),
                   BootstrapAdmin__Username=user, BootstrapAdmin__Password=password,
                   BootstrapAdmin__WorkspaceName="Catalog Smoke",
                   BootstrapAdmin__WorkspaceId="390bcb8d-1051-4c15-a8d3-4a18343750aa")
        with (workspace / "api.log").open("w", encoding="utf-8") as log:
            server = subprocess.Popen(
                ["dotnet", str(ROOT / "src/BusinessForge.ControlApi/bin/Release/net10.0/BusinessForge.ControlApi.dll"),
                 "--urls", origin],
                cwd=ROOT, env=env, stdout=log, stderr=subprocess.STDOUT)
            try:
                for _ in range(80):
                    if server.poll() is not None:
                        raise RuntimeError(f"Isolated Control API exited with code {server.returncode}")
                    try:
                        status, _ = request(origin, "/health")
                        if status == 200:
                            break
                    except OSError:
                        time.sleep(0.1)
                else:
                    raise RuntimeError("Isolated Control API did not become healthy")
                status, login = request(origin, "/api/auth/login", method="POST",
                                        payload={"username": user, "password": password})
                assert status == 200
                token = login["token"]

                def cli(action, *options, session=token):
                    return subprocess.run(
                        [sys.executable, str(ROOT / "scripts/businessforge_cli.py"), "projects", action,
                         "--api-origin", origin, *options], cwd=workspace,
                        env={**env, "BF_CONTROL_API_TOKEN": session}, capture_output=True, text=True, timeout=12)

                denied = cli("list", session="bad-token")
                assert denied.returncode == 1 and "HTTP 401" in denied.stderr
                before = cli("list")
                assert before.returncode == 0, before.stderr
                assert not any(item["project"] == "adapter-real" for item in json.loads(before.stdout))
                created = cli("create", "--slug", "adapter-real", "--name", "Catalog Adapter Real")
                assert created.returncode == 0, created.stderr
                assert json.loads(created.stdout) == {"path": "/api/projects/adapter-real"}
                after = cli("list")
                assert after.returncode == 0, after.stderr
                assert sum(item["project"] == "adapter-real" for item in json.loads(after.stdout)) == 1
                duplicate = cli("create", "--slug", "adapter-real", "--name", "Duplicate")
                assert duplicate.returncode == 1 and "already exists" in duplicate.stderr
                status, detail = request(origin, "/api/projects/adapter-real", token=token)
                assert status == 200 and detail["name"] == "Catalog Adapter Real"
                assert not (sample / "adapter-real.json").exists()
            finally:
                server.terminate()
                try:
                    server.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    server.kill()
                    server.wait()
    print("PASS C-01: real Control API token authorization, list/create, independent detail and conflict.")


if __name__ == "__main__":
    main()
