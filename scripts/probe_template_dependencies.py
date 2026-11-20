#!/usr/bin/env python3
import json
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
POLICY = json.loads((ROOT / "config/dependency-policy.json").read_text(encoding="utf-8"))
TEMPLATE = POLICY["template"]
EVIDENCE = POLICY["templateDependencyEvidence"]


def run(args, cwd=None):
    return subprocess.run(args, cwd=cwd, text=True, capture_output=True)


def main():
    with tempfile.TemporaryDirectory(prefix="businessforge-template-probe-") as temp:
        output = Path(temp) / "TemplateProbe"
        result = run([
            "dotnet", "new", "ca-sln", "--name", "TemplateProbe",
            "--client-framework", "React", "--database", "postgresql",
            "--no-update-check", "--output", str(output),
        ])
        if result.returncode:
            print(result.stdout, end="", file=sys.stderr)
            print(result.stderr, end="", file=sys.stderr)
            return result.returncode

        dependencies = EVIDENCE.get("dependencies", [])
        for dependency in dependencies:
            if dependency.get("ecosystem") != "nuget":
                continue
            expected_name = dependency["name"]
            expected_version = dependency["version"]
            refs = []
            for project in output.rglob("*.csproj"):
                root = ET.parse(project).getroot()
                for package in root.findall(".//PackageReference"):
                    if package.attrib.get("Include", "").lower() == expected_name.lower():
                        refs.append(project.relative_to(output).as_posix())
            if not refs:
                print(f"Template evidence failed: {expected_name} missing from generated projects", file=sys.stderr)
                return 1

            central_versions = {}
            for props in output.rglob("Directory.Packages.props"):
                root = ET.parse(props).getroot()
                for package in root.findall(".//PackageVersion"):
                    name = package.attrib.get("Include")
                    version = package.attrib.get("Version")
                    if name:
                        central_versions[name.lower()] = version
            if central_versions.get(expected_name.lower()) != expected_version:
                print(
                    f"Template evidence failed: {expected_name} expected {expected_version}, "
                    f"found {central_versions.get(expected_name.lower())}",
                    file=sys.stderr,
                )
                return 1

            print(f"Template dependency evidence: {expected_name}@{expected_version}, scope={dependency['scope']}, projects={','.join(sorted(refs))}, decision={dependency['decision']}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
