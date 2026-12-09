#!/usr/bin/env python3
"""Prove T-02 emission compiles and detects a real generated-validator mutation."""
import argparse
import hashlib
import json
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

TOOL = ROOT / "tools/BusinessForge.TestGen/BusinessForge.TestGen.csproj"
MANIFEST = ROOT / "business/projects/crm.json"
CASES = ("LEAD_AMOUNT_MIN_EX_1", "LEAD_AMOUNT_MIN_EX_2")
PACKAGES = {
    "xunit": (("xunit", "2.9.2"), ("xunit.runner.visualstudio", "3.0.0")),
    "nunit": (("NUnit", "4.3.2"), ("NUnit3TestAdapter", "5.0.0")),
}


def run_test(workspace, name, application, source, framework, expected):
    project = workspace / name
    project.mkdir()
    (project / "DomainTests.g.cs").write_bytes(source)
    packages = "\n".join(
        f'    <PackageReference Include="{package}" Version="{version}" />'
        for package, version in PACKAGES[framework]
    )
    (project / "DomainTests.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../{application.name}/src/App.Application/App.Application.csproj" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.12.0" />
{packages}
  </ItemGroup>
</Project>
""")
    result = subprocess.run(
        ["dotnet", "test", "-c", "Release", "--logger", "trx;LogFileName=domain.trx"],
        cwd=project, text=True, capture_output=True, timeout=220,
    )
    trx = project / "TestResults/domain.trx"
    if not trx.is_file():
        raise AssertionError(result.stdout + result.stderr)
    statuses = {item.get("testName").split(".")[-1].removeprefix("Case_"): item.get("outcome")
                for item in ET.parse(trx).findall(".//{*}UnitTestResult")}
    assert statuses == expected, (statuses, result.stdout, result.stderr)
    assert result.returncode == (1 if "Failed" in expected.values() else 0), (result.returncode, statuses)
    assert (project / "DomainTests.g.cs").read_bytes() == source
    print(f"{framework} {name}: {statuses}", flush=True)


def emit(app, path, framework):
    result = subprocess.run(
        ["dotnet", "run", "--no-build", "-c", "Release", "--project", str(TOOL), "--",
         "emit-domain", str(MANIFEST), "--framework", framework,
         "--generated-app", str(app), "--output", str(path)],
        cwd=ROOT, text=True, capture_output=True, timeout=90,
    )
    assert result.returncode == 0, result.stdout + result.stderr
    report = json.loads(result.stdout)
    assert not report["previewOnly"] and report["mappingsCount"] == 2
    assert {case["CaseId"] for case in report["mappings"]} == set(CASES)
    assert any(item["Code"] == "UNSUPPORTED_TEST_CASE" and item["Path"] == "CONTACT_EMAIL_DOMAIN"
               for item in report["rejected"]), report["rejected"]
    source = path.read_bytes()
    assert hashlib.sha256(source).hexdigest() == report["Sha256"]
    assert b"StoredBusinessActionValidation.ValidateAssignLead" in source
    assert b"Evaluator.Evaluate" not in source
    return source


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--framework", choices=("xunit", "nunit", "both"), default="both")
    requested = parser.parse_args().framework
    frameworks = tuple(PACKAGES) if requested == "both" else [requested]
    with tempfile.TemporaryDirectory(prefix="bf-domain-testgen-") as directory:
        root = Path(directory).resolve()
        original = generate(MANIFEST, root / "original")
        mutated_manifest = json.loads(MANIFEST.read_text())
        rule = next(rule for rule in mutated_manifest["rules"] if rule["id"] == "LEAD_AMOUNT_MIN")
        before = json.dumps(rule["examples"], sort_keys=True)
        assert rule["operand"] == 0
        rule["operand"] = 1
        assert json.dumps(rule["examples"], sort_keys=True) == before
        altered = root / "mutated-input"
        altered.mkdir()
        definition = altered / "crm.json"
        definition.write_text(json.dumps(mutated_manifest))
        mutant = generate(definition, root / "mutant")
        subprocess.run(["dotnet", "build", str(TOOL), "-c", "Release"], cwd=ROOT, check=True)
        for framework in frameworks:
            source = emit(original, root / f"{framework}-first.g.cs", framework)
            assert source == emit(original, root / f"{framework}-second.g.cs", framework)
            run_test(root, f"{framework}-green", original, source, framework,
                     {CASES[0]: "Passed", CASES[1]: "Passed"})
            run_test(root, f"{framework}-mutation-red", mutant, source, framework,
                     {CASES[0]: "Passed", CASES[1]: "Failed"})


if __name__ == "__main__":
    main()
