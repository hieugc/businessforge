"""Run the starter export smoke with a disposable Control API and PostgreSQL 17."""
from contextlib import contextmanager
import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import uuid

from api_smoke import ROOT, request
from studio_revision_real_smoke import docker, wait_for


@contextmanager
def host(binary, api_dir, url, config, log):
    api = subprocess.Popen([*binary, "--urls", url], cwd=api_dir, env=config,
                           stdout=log, stderr=subprocess.STDOUT)
    try:
        def ready():
            if api.poll() is not None:
                raise RuntimeError("Disposable starter Control API exited during setup.")
            return request(url, "/health")[0] == 200

        wait_for(ready, "Disposable starter Control API did not become healthy.")
        yield
    finally:
        if api.poll() is None:
            api.terminate()
            try:
                api.wait(timeout=10)
            except subprocess.TimeoutExpired:
                api.kill()
                api.wait(timeout=5)


def main():
    api_dir = ROOT / "src" / "BusinessForge.ControlApi"
    dll = api_dir / "bin" / "Release" / "net10.0" / "BusinessForge.ControlApi.dll"
    if not dll.is_file():
        raise RuntimeError("Build BusinessForge.ControlApi in Release first.")
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        url = f"http://127.0.0.1:{listener.getsockname()[1]}"

    env = {key: val for key, val in os.environ.items() if not key.upper().startswith(
        ("OTEL_", "CONNECTIONSTRINGS__", "GENERATION__", "TEMPLATECATALOG__", "BOOTSTRAPADMIN__"))}
    db_password = secrets.token_hex(24)
    name = "bf-starter-smoke-" + uuid.uuid4().hex[:12]
    container = docker("run", "--rm", "-d", "--pull=never", "--name", name, "-p", "127.0.0.1::5432",
                       "-e", "POSTGRES_PASSWORD", "postgres:17-alpine",
                       env={**env, "POSTGRES_PASSWORD": db_password})
    try:
        port = int(docker("port", container, "5432/tcp").rsplit(":", 1)[1])
        wait_for(lambda: subprocess.run(
            ["docker", "exec", container, "pg_isready", "-h", "127.0.0.1", "-U", "postgres"],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=5,
        ).returncode == 0, "Disposable PostgreSQL did not become ready.")
        with tempfile.TemporaryDirectory(prefix="bf-starter-smoke-") as temp:
            workspace = Path(temp)
            account, foreign = "starter-owner", "starter-foreign"
            password, foreign_password = ["SmokeZ9!" + secrets.token_hex(12) for _ in range(2)]
            workspace_id, foreign_id = [str(uuid.uuid4()) for _ in range(2)]
            project = "inventory"
            projects = workspace / ".businessforge" / "workspaces" / workspace_id / "projects"
            projects.mkdir(parents=True)
            shutil.copy2(ROOT / "business" / "projects" / f"{project}.json", projects)
            env.update({
                "ASPNETCORE_ENVIRONMENT": "Development",
                "DOTNET_ENVIRONMENT": "Development",
                "BUSINESSFORGE_ROOT": str(workspace),
                "JWT_SECRET": "starter-smoke-" + secrets.token_hex(32),
                "ConnectionStrings__Metadata": f"Host=127.0.0.1;Port={port};Database=postgres;"
                                                f"Username=postgres;Password={db_password}",
                "ConnectionStrings__TemplateCatalog": "",
                "OTEL_SDK_DISABLED": "true",
                "Generation__TrustedRepositoryRoot": str(ROOT),
                "Generation__PythonExecutable": sys.executable,
            })

            def bootstrap(user, key, scope, starter):
                return {**env, "BootstrapAdmin__Username": user, "BootstrapAdmin__Password": key,
                        "BootstrapAdmin__WorkspaceId": scope, "BootstrapAdmin__WorkspaceName": user,
                        "Generation__EnableStarterExecutor": starter}

            binary = ["dotnet", str(dll)]
            with (workspace / "control.log").open("w+") as log:
                subprocess.run([*binary, "--migrate-metadata"], cwd=api_dir, env=env,
                               stdout=log, stderr=subprocess.STDOUT, timeout=40, check=True)
                with host(binary, api_dir, url, bootstrap(foreign, foreign_password, foreign_id, "false"), log):
                    pass
                with host(binary, api_dir, url, bootstrap(account, password, workspace_id, "true"), log):
                    subprocess.run([sys.executable, str(ROOT / "tests/E2E/starter_worker_smoke.py")],
                                   cwd=ROOT, timeout=270, check=True, env={
                                       **env, "BF_SMOKE_URL": url, "BF_SMOKE_PROJECT": project,
                                       "BF_SMOKE_USERNAME": account, "BF_SMOKE_PASSWORD": password,
                                       "BF_SMOKE_FOREIGN_USERNAME": foreign,
                                       "BF_SMOKE_FOREIGN_PASSWORD": foreign_password,
                                   })
    finally:
        docker("rm", "-f", container)


if __name__ == "__main__":
    main()
