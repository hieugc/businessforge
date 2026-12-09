"""Verification gates for the approved normalized Clean Architecture starter."""
import json
import os
import re
import subprocess
import tempfile
import time
import urllib.request
from pathlib import Path

from audit_dependencies import package_nuget_license
from scaffold_preflight import POLICY


def audit_licenses(root):
    policy = json.loads(POLICY.read_text())
    packages = {}
    for file in sorted(root.glob("src/*/obj/project.assets.json")):
        manifest = json.loads(file.read_text())
        for path, meta in manifest["libraries"].items():
            if meta.get("type") != "package":
                continue
            package, version = path.rsplit("/", 1)
            license_name = package_nuget_license(
                package, version, manifest["packageFolders"], policy["legacyNugetLicenseOverrides"])
            if license_name not in policy["allowedLicenses"]:
                raise ValueError(f"Unapproved resolved NuGet license: {package}@{version} ({license_name})")
            if package.casefold().startswith(("automapper", "mediatr")):
                raise ValueError("Excluded upstream dependency was resolved: " + package)
            packages[path] = license_name
    if not packages:
        raise ValueError("Expected dependency graph evidence from restored projects")
    return packages


def smoke_health(root):
    configuration = dict(os.environ) | {
        "Auth__Authority": "https://issuer.invalid", "Auth__Audience": "normalized-probe",
        "Auth__WorkspaceId": "00000000-0000-4000-8000-000000000001",
        "ConnectionStrings__Application": "Host=127.0.0.1;Port=1;Database=probe;Username=probe",
    }
    web = root / "src/App.Web"
    with tempfile.TemporaryDirectory(prefix="bf-health-log-") as directory:
        return _probe_host(web, configuration, Path(directory) / "host.log")


def _probe_host(web, configuration, output):
    with output.open("w") as log, subprocess.Popen(
        ["dotnet", str(web / "bin/Release/net10.0/App.Web.dll"), "--urls", "http://127.0.0.1:0"],
        cwd=web, env=configuration, stdout=log, stderr=subprocess.STDOUT,
    ) as host:
        try:
            for _ in range(80):
                ready = re.search(r"Now listening on: (http://127\.0\.0\.1:\d+)", output.read_text())
                if ready:
                    with urllib.request.urlopen(ready[1] + "/health", timeout=4) as response:
                        assert response.status == 200 and json.load(response)["status"] == "ok"
                    return
                if host.poll() is not None:
                    break
                time.sleep(0.25)
            raise RuntimeError("Generated health did not answer: " + output.read_text()[-2000:])
        finally:
            if host.poll() is None:
                host.terminate()
                try:
                    host.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    host.kill()
                    host.wait(timeout=5)


def audit_npm_licenses(frontend):
    policy = json.loads(POLICY.read_text())
    lock = json.loads((frontend / "package-lock.json").read_text())
    audited = 0
    for path, metadata in sorted(lock["packages"].items()):
        if not path.startswith("node_modules/") or not metadata.get("version"):
            continue
        target = frontend / path / "package.json"
        if not target.resolve().is_relative_to(frontend.resolve()):
            raise ValueError("npm lock resolved outside of the generated frontend")
        if not target.is_file():
            if metadata.get("optional") or metadata.get("os") or metadata.get("cpu"):
                continue
            raise ValueError("Unresolved installed npm package: " + path)
        package = json.loads(target.read_text())
        name, version = package["name"], metadata["version"]
        if package["version"] != version:
            raise ValueError("Installed npm package disagrees with lock: " + name)
        license_name = package.get("license")
        override = policy["resolvedLicenseExceptions"].get(f"npm:{name}@{version}")
        if license_name not in policy["allowedLicenses"] and (not override or override["license"] != license_name):
            raise ValueError(f"Unapproved resolved npm license: {name}@{version} ({license_name})")
        audited += 1
    if not audited:
        raise ValueError("Expected npm license evidence from installed lock")
    return audited
