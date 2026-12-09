#!/usr/bin/env python3
"""Use the real Control API and login against a configured catalog PostgreSQL database.

The supplied connection may be read-only: the smoke reads and submits invalid
data, but never creates a record. No test authentication bypass is used.
"""
import os
import secrets
import socket
import subprocess
import tempfile
import time
from pathlib import Path
from urllib.error import URLError
from uuid import uuid4

from api_smoke import ROOT, request


def main():
    connection = os.environ["BF_TEMPLATE_SMOKE_CONNECTION"]
    workspace_id = str(uuid4())
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        port = listener.getsockname()[1]
    base = f"http://127.0.0.1:{port}"
    password = "LocalFixture2!" + secrets.token_urlsafe(15)
    env = {k: v for k, v in os.environ.items()
           if not k.startswith(("ConnectionStrings__", "BootstrapAdmin__", "TemplateCatalog__", "Generation__", "BF_TEMPLATE_"))}
    with tempfile.TemporaryDirectory(prefix="bf-template-native-api-") as directory:
        env.update(BUSINESSFORGE_ROOT=directory, JWT_SECRET=secrets.token_urlsafe(48),
                   BootstrapAdmin__Username="catalog-native-smoke", BootstrapAdmin__Password=password,
                   BootstrapAdmin__WorkspaceId=workspace_id, BootstrapAdmin__WorkspaceName="Catalog native smoke",
                   TemplateCatalog__WorkspaceId=workspace_id, ConnectionStrings__TemplateCatalog=connection)
        project = ROOT / "src/BusinessForge.ControlApi/BusinessForge.ControlApi.csproj"
        with (Path(directory) / "api.log").open("w", encoding="utf-8") as log:
            process = subprocess.Popen(["dotnet", "run", "--no-build", "--no-launch-profile", "--configuration", "Release",
                                        "--project", str(project), "--urls", base], cwd=ROOT, env=env,
                                       stdout=log, stderr=subprocess.STDOUT)
            try:
                for _ in range(60):
                    if process.poll() is not None:
                        raise RuntimeError(f"Control API exited before health check ({process.returncode})")
                    try:
                        if request(base, "/health")[0] == 200:
                            break
                    except (URLError, TimeoutError):
                        time.sleep(0.25)
                else:
                    raise RuntimeError("Control API did not start")
                assert request(base, "/api/templates")[0] == 401
                status, login = request(base, "/api/auth/login", "POST",
                                        {"username": "catalog-native-smoke", "password": password})
                assert status == 200, f"Login returned {status}"
                token = login["token"]
                status, before = request(base, "/api/templates", token=token)
                assert status == 200, f"Catalog GET returned {status}"
                assert before["canCreate"]
                assert any(item["name"] == "Read-only lookup" and item["version"] == "1.0.0" for item in before["items"])
                status, errors = request(base, "/api/templates", "POST", {"name": "   ", "version": "1.0.0"}, token=token)
                assert status == 400 and errors["errors"]["name"], f"Invalid create returned {status}"
                status, after = request(base, "/api/templates", token=token)
                assert status == 200 and before["total"] == after["total"]
                print("PASS: real native login; PostgreSQL catalog GET 200; anonymous 401; invalid POST 400 with no write.")
                if os.environ.get("BF_TEMPLATE_BROWSER") == "1":
                    browser = {k: v for k, v in os.environ.items() if k != "BF_TEMPLATE_SMOKE_CONNECTION"}
                    browser.update(BF_TEMPLATE_BROWSER_API=base, BF_TEMPLATE_BROWSER_USER="catalog-native-smoke",
                                   BF_TEMPLATE_BROWSER_PASSWORD=password)
                    subprocess.run(["node", str(ROOT / "tests/E2E/native-template-catalog-browser-smoke.cjs")],
                                   env=browser, check=True, timeout=55)

            finally:
                process.terminate()
                try:
                    process.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait(timeout=5)


if __name__ == "__main__":
    main()
