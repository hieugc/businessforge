"""Run the pinned SDK compiler's architecture analyzer on the generated Release build."""
import json
import os
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path
from xml.etree.ElementTree import Element, SubElement, ElementTree

ASSEMBLIES = frozenset({"App.Domain", "App.Application", "App.Infrastructure", "App.Web"})
ANALYZER = Path(__file__).resolve().parents[1] / "tools/BusinessForge.ArchitectureAnalyzer"
MODELGEN = Path(__file__).resolve().parents[1] / "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"


def build_with_conformance(run, command, stage, temporary, projects):
    expected = {Path(path).stem for path in projects.values()}
    if expected != ASSEMBLIES:
        raise ValueError("Architecture semantic analysis requires the four declared starter projects")
    scratch = Path(temporary) / "architecture"
    scratch.mkdir()
    assembly_dir = scratch / "compiler-analyzer"
    run("dotnet", "build", ANALYZER / "BusinessForge.ArchitectureAnalyzer.csproj",
        "--configuration", "Release", "--output", assembly_dir)
    analyzer = assembly_dir / "BusinessForge.ArchitectureAnalyzer.dll"
    if not analyzer.is_file() or analyzer.is_symlink():
        raise ValueError("The pinned SDK architecture analyzer did not build")

    targets = scratch / "BusinessForge.Architecture.targets"
    project = Element("Project")
    condition = " Or ".join(f"'$(MSBuildProjectName)' == '{name}'" for name in sorted(expected))
    props = SubElement(project, "PropertyGroup", {"Condition": condition})
    SubElement(props, "RunAnalyzers").text = "true"
    SubElement(props, "RunAnalyzersDuringBuild").text = "true"
    SubElement(props, "ErrorLog").text = str(scratch / "$(MSBuildProjectName).sarif") + ",version=2.1"
    SubElement(props, "WarningsAsErrors").text = "$(WarningsAsErrors);AD0001;CS8032;CS9057"
    item_group = SubElement(project, "ItemGroup", {"Condition": condition})
    SubElement(item_group, "Analyzer", {"Include": str(analyzer)})
    SubElement(item_group, "CompilerVisibleProperty", {"Include": "MSBuildProjectDirectory"})
    ElementTree(project).write(targets, encoding="utf-8", xml_declaration=True)
    run(*command, f"-p:CustomBeforeMicrosoftCommonTargets={targets}", cwd=stage, workspace=stage)
    proof = json.loads(run("dotnet", "run", "--no-build", "--configuration", "Release",
                           "--project", MODELGEN, "--", "--architecture-compiler-proof", scratch))
    if proof.get("status") != "Passed" or set(proof.get("checkedProjects", ())) != expected:
        raise ValueError("Missing or incomplete Roslyn architecture compiler evidence")
    return proof


def validate_csharp_architecture(root, modelgen_proj, stage, plan_digest):
    """Run C# ArchitectureConformanceValidator on the staged application before publication."""
    result = subprocess.run(
        ["dotnet", "run", "--no-build", "--configuration", "Release", "--project", str(modelgen_proj),
         "--", "--architecture-validate", str(stage), plan_digest],
        cwd=root, text=True, capture_output=True, check=False,
    )
    if result.returncode != 0:
        raise ValueError("C# Architecture conformance failed: " + (result.stdout or result.stderr))


def emit_csharp_validation(run, modelgen_proj, temp, ir):
    """Emit BusinessValidation.g.cs and rule metadata through ModelGen C#."""
    ir_path = temp / "compiled-ir.json"
    ir_path.write_text(json.dumps(ir), encoding="utf-8")
    return json.loads(run("dotnet", "run", "--no-build", "--configuration", "Release",
                          "--project", modelgen_proj, "--", "--emit-validation", ir_path))


def run_generated_domain_tests(run, root, manifest, stage, temp, ir, *, verify=True):
    """Emit and execute generated BusinessForge.TestGen domain tests when rule examples exist."""
    if not verify or not any(rule.get("examples") for rule in ir.get("rules", [])):
        return {
            "status": "NotRun",
            "reason": "Generated test project and executable test adapter are not implemented.",
            "executed": False,
            "passed": 0,
            "failed": 0,
        }
    test_tool = root / "tools/BusinessForge.TestGen/BusinessForge.TestGen.csproj"
    run("dotnet", "build", test_tool, "--configuration", "Release")
    test_dir = temp / "domain-tests"
    test_dir.mkdir(exist_ok=True)
    test_file = test_dir / "DomainTests.g.cs"
    run("dotnet", "run", "--no-build", "--configuration", "Release", "--project", test_tool,
        "--", "emit-domain", manifest, "--framework", "xunit", "--generated-app", stage, "--output", test_file)
    app_csproj = os.path.relpath(
        (stage / "src/App.Application/App.Application.csproj").resolve(),
        test_dir.resolve(),
    )
    (test_dir / "DomainTests.csproj").write_text(
        "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
        "  <PropertyGroup>\n"
        "    <TargetFramework>net10.0</TargetFramework>\n"
        "    <IsTestProject>true</IsTestProject>\n"
        "  </PropertyGroup>\n"
        "  <ItemGroup>\n"
        f"    <ProjectReference Include=\"{app_csproj}\" />\n"
        "    <PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"17.12.0\" />\n"
        "    <PackageReference Include=\"xunit\" Version=\"2.9.2\" />\n"
        "    <PackageReference Include=\"xunit.runner.visualstudio\" Version=\"3.0.0\" />\n"
        "  </ItemGroup>\n"
        "</Project>\n",
        encoding="utf-8",
    )
    run("dotnet", "test", "-c", "Release", "--logger", "trx;LogFileName=domain.trx", cwd=test_dir, workspace=temp)
    outcomes = [
        item.get("outcome")
        for item in ET.parse(test_dir / "TestResults/domain.trx").findall(".//{*}UnitTestResult")
    ]
    passed_count = sum(1 for o in outcomes if o == "Passed")
    failed_count = sum(1 for o in outcomes if o != "Passed")
    if passed_count <= 0 or failed_count != 0:
        raise ValueError(f"Generated domain tests failed: passed={passed_count}, failed={failed_count}")
    return {
        "status": "Passed",
        "executed": True,
        "passed": passed_count,
        "failed": failed_count,
    }
