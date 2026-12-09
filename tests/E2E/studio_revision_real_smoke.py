"""Run the Studio two-editor smoke against an isolated Control API and PostgreSQL."""
import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import tempfile
import time
import uuid

from api_smoke import ROOT, request


def docker(*args, **kwargs):
    return subprocess.check_output(["docker", *args], text=True, timeout=45, **kwargs).strip()


def wait_for(check, message):
    deadline = time.monotonic() + 30
    while time.monotonic() < deadline:
        try:
            if check():
                return
        except OSError:
            pass
        time.sleep(0.25)
    raise RuntimeError(message)


def main():
    api_dir = ROOT / "src" / "BusinessForge.ControlApi"
    dll = api_dir / "bin" / "Release" / "net10.0" / "BusinessForge.ControlApi.dll"
    if not dll.is_file():
        raise RuntimeError("Build BusinessForge.ControlApi in Release first.")
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        port = listener.getsockname()[1]
    base_url = f"http://127.0.0.1:{port}"
    db_password = secrets.token_hex(24)
    env = {key: val for key, val in os.environ.items() if not key.upper().startswith(
        ("OTEL_", "CONNECTIONSTRINGS__", "GENERATION__", "TEMPLATECATALOG__", "BOOTSTRAPADMIN__"))}
    # Use the existing pinned test image only; this never points to a shared DB.
    name = "bf-studio-revision-" + uuid.uuid4().hex[:12]
    container = docker("run", "--rm", "-d", "--pull=never", "--name", name, "-p", "127.0.0.1::5432",
                       "-e", "POSTGRES_PASSWORD", "postgres:17-alpine",
                       env={**env, "POSTGRES_PASSWORD": db_password})
    try:
        db_port = int(docker("port", container, "5432/tcp").rsplit(":", 1)[1])
        wait_for(lambda: subprocess.run(
            ["docker", "exec", container, "pg_isready", "-h", "127.0.0.1", "-U", "postgres"],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=5,
        ).returncode == 0, "Disposable database did not become ready.")
        with tempfile.TemporaryDirectory(prefix="bf-studio-revision-") as temp:
            workspace = Path(temp)
            workspace_id = str(uuid.uuid4())
            project_dir = workspace / ".businessforge" / "workspaces" / workspace_id / "projects"
            project_dir.mkdir(parents=True)
            shutil.copy2(ROOT / "business" / "projects" / "crm.json", project_dir / "crm.json")
            username = "studio-revision-smoke"
            password = "SmokeZ9!" + secrets.token_hex(12)
            env.update({
                "ASPNETCORE_ENVIRONMENT": "Development",
                "DOTNET_ENVIRONMENT": "Development",
                "BUSINESSFORGE_ROOT": str(workspace),
                "JWT_SECRET": "studio-smoke-" + secrets.token_hex(32),
                "BootstrapAdmin__Username": username,
                "BootstrapAdmin__Password": password,
                "BootstrapAdmin__WorkspaceId": workspace_id,
                "BootstrapAdmin__WorkspaceName": "Disposable Studio regression",
                "ConnectionStrings__Metadata": f"Host=127.0.0.1;Port={db_port};Database=postgres;"
                                                f"Username=postgres;Password={db_password}",
                "ConnectionStrings__TemplateCatalog": "",
                "Generation__EnableStarterExecutor": "false",
                "OTEL_SDK_DISABLED": "true",
            })
            with (workspace / "api.log").open("w+") as log:
                binary = ["dotnet", str(dll)]
                subprocess.run(binary + ["--migrate-metadata"], cwd=api_dir, env=env,
                               stdout=log, stderr=subprocess.STDOUT, timeout=40, check=True)
                with subprocess.Popen(binary + ["--urls", base_url], cwd=api_dir, env=env,
                                      stdout=log, stderr=subprocess.STDOUT) as api:
                    try:
                        def healthy():
                            if api.poll() is not None:
                                raise RuntimeError("Disposable Control API exited during setup.")
                            return request(base_url, "/health")[0] == 200
                        wait_for(healthy, "Disposable Control API did not become healthy.")
                        subprocess.run(["node", str(ROOT / "tests/E2E/studio-revision-real-browser-smoke.cjs")],
                                       cwd=ROOT, timeout=80, check=True, env={
                                           **os.environ, "BF_SMOKE_URL": base_url,
                                           "BF_SMOKE_USERNAME": username, "BF_SMOKE_PASSWORD": password,
                                       })
                        head_count = docker("exec", container, "psql", "-U", "postgres", "-Atqc",
                                            "SELECT count(*) FROM project_revisions WHERE project_id = 'crm';")
                        if head_count != "1":
                            raise RuntimeError(f"Expected a single committed CRM revision; got {head_count}.")
                        print("PASS: disposable PostgreSQL contains exactly one CRM revision.")
                    finally:
                        if api.poll() is None:
                            api.terminate()
                            try:
                                api.wait(timeout=10)
                            except subprocess.TimeoutExpired:
                                api.kill()
                                api.wait(timeout=5)
    finally:
        docker("rm", "-f", container)


if __name__ == "__main__":
    main()
