"""BE-01: project the approved upstream four-layer layout into safe project files."""
import hashlib
import io
import json
import os
import posixpath
import re
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path, PurePosixPath

from scaffold_preflight import NAME, POLICY, VERSION, archive_proof

CORE = ("Domain", "Application", "Infrastructure", "Web")
NON_CORE = {"Shared", "ServiceDefaults"}
PROFILE = ("modular-monolith-clean-ddd-vslice", "1.0.0")


def upstream_projects():
    policy = json.loads(POLICY.read_text())
    home = Path(os.environ.get("DOTNET_CLI_HOME", Path.home()))
    path = home / ".templateengine/packages" / f"{NAME}.{VERSION}.nupkg"
    proof = archive_proof(path, policy)
    data = path.read_bytes()
    if hashlib.sha256(data).hexdigest() != proof["packageSha256"]:
        raise ValueError("Template package changed after verification")
    with zipfile.ZipFile(io.BytesIO(data)) as package:
        projects = {role: package.read(f"content/src/{role}/{role}.csproj") for role in CORE}
    return proof, projects


def _read_project(role, data):
    element = ET.fromstring(data)
    sdk = "Microsoft.NET.Sdk.Web" if role == "Web" else "Microsoft.NET.Sdk"
    if element.tag != "Project" or element.get("Sdk") != sdk:
        raise ValueError(f"{role}: unexpected upstream SDK")
    wanted, removed = set(), set()
    for item in element.findall(".//ProjectReference"):
        raw = item.get("Include") or ""
        match = re.fullmatch(r"\.\.[\\/]([A-Za-z]+)[\\/]([A-Za-z]+)\.csproj", raw)
        if not match or match.group(1) != match.group(2):
            raise ValueError(f"{role}: unexpected upstream project reference")
        parent = match.group(1)
        if parent in CORE and parent != role:
            wanted.add(parent)
        elif parent in NON_CORE:
            removed.add(parent)
        else:
            raise ValueError(f"{role}: unreviewed upstream reference {parent}")
    return sdk, wanted, removed


def project_files(plan, upstream):
    """Return plan-owned files without carrying NuGet refs, imported targets, or source."""
    if (plan["profileId"], plan["profileVersion"]) != PROFILE:
        raise ValueError("Pinned Clean Architecture projection does not support this profile")
    if set(upstream) != set(CORE):
        raise ValueError("Pinned core projects are missing or unexpected")
    projects = {row["projectId"]: row for row in plan["projects"] if row["projectId"] in CORE}
    if len(projects) != len(CORE) or sum(row["projectId"] in CORE for row in plan["projects"]) != len(CORE):
        raise ValueError("GenerationPlan requires exactly one of each core project")
    planned_edges = {role: set() for role in CORE}
    for ref in plan["projectReferences"]:
        source, target = ref["fromProject"], ref["toProject"]
        if (source not in CORE or target not in CORE or source == target
                or ref["referenceKind"] != "ProjectReference" or target in planned_edges[source]):
            raise ValueError("GenerationPlan contains an unsupported project reference")
        planned_edges[source].add(target)
    rendered, receipt, paths = {}, [], {}
    for role, project in projects.items():
        root = PurePosixPath(project["relativeRoot"])
        app = project["namespaceRoot"]
        expected_kind = "Web" if role == "Web" else "Library"
        if (root.is_absolute() or len(root.parts) != 2 or root.parts[0] != "src"
                or root.name != app or not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)*", app)
                or project["projectKind"] != expected_kind
                or not re.fullmatch(r"10\.0\.\d+", project["templateVersion"] or "")):
            raise ValueError(f"{role}: unsupported project ownership or SDK mapping")
        paths[role] = root / f"{app}.csproj"
    if len(set(paths.values())) != len(CORE):
        raise ValueError("GenerationPlan projects must have distinct output paths")

    for role in CORE:
        sdk, edges, omitted = _read_project(role, upstream[role])
        if not edges <= planned_edges[role]:
            raise ValueError(f"{role}: GenerationPlan removed a pinned core dependency")
        path = paths[role]
        project = ET.Element("Project", {"Sdk": sdk})
        settings = ET.SubElement(project, "PropertyGroup")
        for name, value in (("TargetFramework", "net10.0"), ("RootNamespace", path.stem),
                            ("AssemblyName", path.stem), ("ImplicitUsings", "enable"), ("Nullable", "enable")):
            ET.SubElement(settings, name).text = value
        if planned_edges[role]:
            items = ET.SubElement(project, "ItemGroup")
            for target in sorted(planned_edges[role]):
                reference = posixpath.relpath(paths[target], path.parent)
                ET.SubElement(items, "ProjectReference", {"Include": reference})
        ET.indent(project, space="  ")
        rendered[path.as_posix()] = ET.tostring(project, encoding="unicode") + "\n"
        receipt.append({"role": role, "path": path.as_posix(),
                        "upstreamSha256": hashlib.sha256(upstream[role]).hexdigest(),
                        "omittedNonCoreReferences": sorted(omitted)})
    return rendered, receipt
