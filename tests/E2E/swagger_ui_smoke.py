#!/usr/bin/env python3
"""Verify real Development-only OpenAPI/Swagger and unchanged JWT protection."""
import json
import os
import secrets
import socket
import subprocess
import tempfile
import time
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[2]
API = ROOT / "src/BusinessForge.ControlApi"


def get(base, path):
    try:
        with urlopen(base + path, timeout=4) as response:
            return response.status, response.read()
    except HTTPError as error:
        return error.code, error.read()


def verify(environment):
    with tempfile.TemporaryDirectory(prefix="bf-swagger-") as temporary, socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        base = f"http://127.0.0.1:{listener.getsockname()[1]}"
        listener.close()
        env = os.environ.copy()
        env.update({
            "ASPNETCORE_ENVIRONMENT": environment, "DOTNET_ENVIRONMENT": environment,
            "BUSINESSFORGE_ROOT": temporary, "JWT_SECRET": secrets.token_hex(32),
            "BootstrapAdmin__Username": "swagger-smoke-admin",
            "BootstrapAdmin__Password": "SwaggerSmoke123!", "BootstrapAdmin__WorkspaceId": "11111111-1111-4111-8111-111111111111",
            "BootstrapAdmin__WorkspaceName": "Swagger Smoke Workspace",
            "ConnectionStrings__Metadata": "", "ConnectionStrings__TemplateCatalog": "",
        })
        with (Path(temporary) / "api.log").open("w+", encoding="utf-8") as log:
            command = ["dotnet", str(API / "bin/Release/net10.0/BusinessForge.ControlApi.dll"), "--urls", base]
            with subprocess.Popen(command, cwd=API, env=env, stdout=log, stderr=subprocess.STDOUT) as process:
                try:
                    for _ in range(60):
                        if process.poll() is not None:
                            log.seek(0)
                            raise RuntimeError("Swagger test host exited: " + log.read()[-2000:])
                        try:
                            if get(base, "/health")[0] == 200:
                                break
                        except (URLError, TimeoutError):
                            time.sleep(0.2)
                    else:
                        raise RuntimeError("Swagger test host did not become ready")
                    ui, html = get(base, "/swagger/index.html")
                    document, payload = get(base, "/openapi/v1.json")
                    if environment == "Production":
                        assert (ui, document) == (404, 404), (ui, document)
                    else:
                        assert ui == 200 and b"Swagger UI" in html
                        initializer, script = get(base, "/swagger/index.js")
                        assert initializer == 200 and b"../openapi/v1.json" in script
                        assert document == 200, (document, payload[:400])
                        spec = json.loads(payload)
                        assert spec["openapi"].startswith("3.0.")
                        assert spec["components"]["securitySchemes"]["Bearer"]["scheme"] == "bearer"
                        assert spec["paths"]["/api/projects"]["get"]["security"] == [{"Bearer": []}]
                        assert not spec["paths"]["/health"]["get"].get("security")
                        assert not spec["paths"]["/api/auth/login"]["post"].get("security")
                    assert get(base, "/api/projects")[0] == 401
                finally:
                    process.terminate()
                    process.wait(timeout=8)


if __name__ == "__main__":
    verify("Development")
    verify("Production")
    print("PASS: dev Swagger UI and OpenAPI, JWT metadata, health/login public, production routes disabled.")
