"""Run the pinned SDK compiler's architecture analyzer on the generated Release build."""
import json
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
