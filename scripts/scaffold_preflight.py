#!/usr/bin/env python3
"""Inspect the pinned upstream scaffold in isolation; never publish it as an app."""
import hashlib
import json
import os
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
POLICY = ROOT / "config/dependency-policy.json"
PROFILE = ROOT / "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json"
NAME = "Clean.Architecture.Solution.Template"
VERSION = "10.8.0"
# The SHA pins bytes in addition to the project-level NuGet version pin.
SHA256 = "5cd6ffe4c31d61084b52fc8125f549be964c2b4daf57990a01e5c070ca6b278d"


def command(arguments, cwd, env):
    subprocess.run(arguments, cwd=cwd, env=env, check=True, capture_output=True, text=True, timeout=60)


def archive_proof(path, policy):
    if (path.is_symlink() or not path.is_file() or path.stat().st_size > 2 * 1024 * 1024
            or hashlib.sha256(path.read_bytes()).hexdigest() != SHA256):
        raise ValueError("Pinned template package missing or SHA-256 mismatch; run scripts/init.sh")
    with zipfile.ZipFile(path) as archive:
        marker = ET.fromstring(archive.read(NAME + ".nuspec"))
        version = marker.findtext(".//{*}version")
        name = marker.findtext(".//{*}id")
        license_name = marker.findtext(".//{*}license")
        if (name, version, license_name) != (NAME, VERSION, policy["template"]["license"]):
            raise ValueError("Template nuspec does not match the approved package")
        for member in archive.namelist():
            if member.endswith("/.template.config/template.json"):
                if json.loads(archive.read(member).decode("utf-8-sig")).get("postActions"):
                    raise ValueError("Template post-actions are not approved in probe mode")
    return {"name": name, "version": version, "license": license_name, "packageSha256": SHA256}


def inspect_tree(root, policy):
    paths, projects, refs, package_versions, npm = [], [], set(), {}, {}
    for file in sorted(root.rglob("*")):
        if file.is_symlink():
            raise ValueError("Scaffold output contains a symbolic link")
        if not file.is_file():
            continue
        relative = file.relative_to(root).as_posix()
        paths.append(relative)
        if file.suffix == ".csproj" or file.name == "Directory.Packages.props":
            csproject = ET.parse(file).getroot()
            if file.suffix == ".csproj":
                projects.append(relative)
                for node in csproject.findall(".//{*}PackageReference"):
                    if node.get("Include"):
                        refs.add(node.get("Include"))
            for node in csproject.findall(".//{*}PackageVersion"):
                if node.get("Include"):
                    package_versions[node.get("Include")] = node.get("Version")
        elif file.name == "package.json":
            doc = json.loads(file.read_text(encoding="utf-8-sig"))
            for section in ("dependencies", "devDependencies", "optionalDependencies"):
                npm.update(doc.get(section, {}))
    exclusions = {p["name"].lower(): p for p in policy["templateDependencyEvidence"]["excludedDependencies"]}
    blocked = [{"name": name, "version": package_versions.get(name),
                "reason": exclusions[name.lower()]["rationale"]} for name in sorted(refs)
               if name.lower() in exclusions]
    if any(path.endswith("/obj/project.assets.json") or "/node_modules/" in path for path in paths):
        raise ValueError("Template probe unexpectedly performed a dependency restore")
    return {
        "layoutSha256": hashlib.sha256("\n".join(paths).encode()).hexdigest(),
        "fileCount": len(paths), "projects": projects,
        "nugetDirect": [{"name": name, "version": package_versions.get(name)} for name in sorted(refs)],
        "npmDirect": [{"name": name, "version": version} for name, version in sorted(npm.items())],
        "blockedDependencies": blocked,
    }


def main():
    policy = json.loads(POLICY.read_text())
    if policy["template"]["name"] != NAME or policy["template"]["version"] != VERSION:
        raise ValueError("Review and update the known scaffold package hash before changing the template pin")
    inherited_home = Path(os.environ.get("DOTNET_CLI_HOME", Path.home()))
    package = inherited_home / ".templateengine/packages" / f"{NAME}.{VERSION}.nupkg"
    proof = archive_proof(package, policy)
    profile = json.loads(PROFILE.read_text())
    if profile["frontendPresentation"] != "ReactSPA" or profile["persistenceProvider"] != "EFCorePostgreSQL":
        raise ValueError("No upstream scaffold mapping for the active architecture profile")
    with tempfile.TemporaryDirectory(prefix="bf-scaffold-review-") as directory:
        scratch = Path(directory).resolve()
        env = dict(os.environ, DOTNET_CLI_HOME=str(scratch / "dotnet-home"), DOTNET_NOLOGO="1",
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
        # Use only the local archive that passed the byte and post-actions checks.
        local_package = scratch / package.name
        data = package.read_bytes()
        if hashlib.sha256(data).hexdigest() != SHA256:
            raise ValueError("Template package changed after review")
        local_package.write_bytes(data)
        command(["dotnet", "new", "install", str(local_package)], scratch, env)
        results = []
        for label in ("first", "second"):
            output = scratch / label
            command(["dotnet", "new", "ca-sln", "--name", "BusinessForgeProbe",
                     "--client-framework", "React", "--database", "postgresql",
                     "--no-update-check", "--output", str(output)], scratch, env)
            results.append(inspect_tree(output, policy))
        if results[0] != results[1]:
            raise ValueError("Expected identical layout and direct dependencies across both scaffolds")
    report = {
        "status": "Blocked", "published": False, "restore": "NotRun", "releaseBuild": "NotRun",
        "template": proof, "requestedProfile": {"id": profile["id"], "version": profile["version"]},
        "deterministicLayout": True, "directDependencyEvidence": results[0],
        "reason": ("Official scaffold declares unapproved packages" if results[0]["blockedDependencies"]
                   else "Official scaffold must pass profile normalization, restore, and full license verification"),
    }
    print(json.dumps(report, indent=2, sort_keys=True))
    return 3


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (ValueError, OSError, ET.ParseError, zipfile.BadZipFile, subprocess.SubprocessError) as error:
        print(f"Scaffold preflight failed: {error}", file=sys.stderr)
        raise SystemExit(2)
