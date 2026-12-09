"""Generation artifact contracts: reference lookup data, ownership, and project graph."""
import hashlib
import json
import re
import subprocess
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path, PurePosixPath

from execution_graph import ProcessRunner

def reference_seeds(ir):
    entities = {e["name"]: e for e in ir["entities"]}
    rows, unsupported = [], []
    used = set()
    for t in sorted(ir["types"], key=lambda t: t.get("id",t.get("name",""))):
        if t["kind"] != "lookup":
            continue
        entity = entities.get(t["lookupEntityId"])
        key, label = t["keyField"], t["labelField"]
        # A reference fixture only owns the declared PK and label. Never invent other fields.
        if (not entity or entity["primaryKey"] != key or
            any(f["required"] and f["name"] not in (key,label) for f in entity["fields"]) or
            any((r["from"] if r["cardinality"] == "manyToOne" else r["to"]) == entity["name"] for r in ir["relationships"])):
            unsupported.append({"typeId":t["id"],"reason":"Additional data or relationship fixture required"})
            continue
        batch = []
        for value in t["values"]:
            raw = value["wireValue"]
            converted = int(raw) if t["baseType"] == "int" else str(uuid.UUID(raw)) if t["baseType"] == "uuid" else raw
            identity = (entity["stableId"],converted)
            if identity in used:
                raise ValueError("Duplicate reference seed key")
            used.add(identity)
            batch.append({"entityId":entity["stableId"],"key":converted,"fields":{key:converted,label:value["label"]}})
        rows.extend(batch)
    return {"profile":"reference","applied":False,
            "rows":sorted(rows,key=lambda r:(r["entityId"],json.dumps(r["key"]))),
            "unsupported":unsupported}

INVENTORY_PATH = "reports/source-inventory.json"
def inventory(root):
    root = Path(root).resolve()
    files = {}
    for path in sorted(root.rglob("*")):
        if path.is_symlink():
            raise ValueError("Symlinks are forbidden in generated source")
        if not path.is_file():
            continue
        rel = path.relative_to(root).as_posix()
        if rel == INVENTORY_PATH:
            continue
        files[rel] = hashlib.sha256(path.read_bytes()).hexdigest()
    return {"version":1,"files":files}

def verify_inventory(root, record):
    expected = record["files"]
    actual = inventory(root)["files"]
    return (["missing:"+p for p in sorted(expected.keys()-actual.keys())] +
            ["added:"+p for p in sorted(actual.keys()-expected.keys())] +
            ["modified:"+p for p in sorted(expected.keys()&actual.keys()) if expected[p] != actual[p]])

def _evaluated_project_items(runner, root, project):
    result = runner.run("dotnet", ["msbuild", str(project), "-nologo", "-nodeReuse:false",
                         "-p:Configuration=Release", "-getItem:ProjectReference,PackageReference,Compile"],
                        cwd=root, workspace=root, timeout=30)
    if result["exitCode"] != 0:
        raise ValueError("MSBuild evaluation failed")
    items = json.loads(result["stdout"])["Items"]
    return ([Path(item["FullPath"]).resolve() for item in items["ProjectReference"]],
            [item["Identity"] for item in items["PackageReference"]],
            [Path(item["FullPath"]).resolve() for item in items["Compile"]])

def check_layout(root, projects, references):
    root = root.resolve()
    known = {p.resolve(): name for name, p in projects.items()}
    expected = {(r["fromProject"], r["toProject"]) for r in references}
    actual, diagnostics = set(), []
    runner = ProcessRunner()
    forbidden_usings = {
        "Domain": ("Microsoft.EntityFrameworkCore", "Npgsql", "App.Application",
                   "App.Infrastructure", "App.Web", "BusinessForge.ControlApi"),
        "Application": ("Microsoft.EntityFrameworkCore", "Npgsql", "App.Infrastructure",
                        "App.Web", "BusinessForge.ControlApi"),
        "Infrastructure": ("App.Web", "BusinessForge.ControlApi"),
        "Web": ("BusinessForge.ControlApi",),
    }
    forbidden_packages = {
        "Domain": ("Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore",
                   "BusinessForge.ControlApi"),
        "Application": ("Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore",
                        "BusinessForge.ControlApi"),
        "Infrastructure": ("BusinessForge.ControlApi",),
        "Web": ("BusinessForge.ControlApi",),
    }
    for name, path in projects.items():
        if not path.resolve().is_relative_to(root) or path.is_symlink() or not path.is_file():
            diagnostics.append("unsafe-project:" + name)
            continue
        try:
            ET.parse(path)
        except ET.ParseError:
            diagnostics.append("invalid-project-xml:" + name)
            continue
        # Project items declared by imports and configuration conditions are part of the effective build graph.
        try:
            project_refs, packages, compiled_sources = _evaluated_project_items(runner, root, path.resolve())
        except (OSError, subprocess.TimeoutExpired, ValueError, KeyError, TypeError):
            diagnostics.append("msbuild-evaluation-failed:" + name)
            continue
        for target in project_refs:
            if target not in known:
                diagnostics.append("unresolved-reference:" + name)
                continue
            pair = (name, known[target])
            if pair in actual:
                diagnostics.append("duplicate-reference:" + ":".join(pair))
            actual.add(pair)
        for package_name in packages:
            if any(package_name == prefix or package_name.startswith(prefix + ".")
                   for prefix in forbidden_packages.get(name, ())):
                diagnostics.append("forbidden-package:" + name + ":" + package_name)
        project_root = path.parent.resolve()
        if any(not source.is_relative_to(project_root) for source in compiled_sources):
            diagnostics.append("compile-source-outside-project:" + name)
        for source in sorted(path.parent.rglob("*.cs")):
            if source.is_symlink() or any(part in ("bin", "obj") for part in source.parts):
                continue
            relative = source.resolve().relative_to(root).as_posix()
            try:
                lines = source.read_text(encoding="utf-8").splitlines()
            except (OSError, UnicodeDecodeError):
                diagnostics.append("unreadable-source:" + relative)
                continue
            for line_number, line in enumerate(lines, 1):
                for forbidden in forbidden_usings.get(name, ()):
                    if re.search(r"^\s*using\s+" + re.escape(forbidden) + r"\b", line):
                        diagnostics.append(
                            "forbidden-using:" + name + ":" + relative + ":" + str(line_number) + ":" + forbidden
                        )
                if (name == "Web" and source.name == "BusinessQueryEndpoints.g.cs"
                        and re.search(r"\bnew\s+[A-Za-z_]\w*DbContext\s*\(", line)):
                    diagnostics.append(
                        "endpoint-constructs-dbcontext:" + source.name + ":" + str(line_number)
                    )
    diagnostics += ["unexpected-reference:" + ":".join(p) for p in sorted(actual - expected)]
    diagnostics += ["missing-reference:" + ":".join(p) for p in sorted(expected - actual)]

    graph = {name: [] for name in projects}
    for source, target in actual:
        graph.setdefault(source, []).append(target)
    visiting, visited = set(), set()
    def visit(node):
        if node in visiting:
            return True
        if node in visited:
            return False
        visiting.add(node)
        for dependency in graph.get(node, ()):
            if visit(dependency):
                return True
        visiting.remove(node)
        visited.add(node)
        return False
    if any(visit(node) for node in sorted(graph) if node not in visited):
        diagnostics.append("project-reference-cycle")

    checked_rules = [
        "msbuild-evaluated-project-items", "project-reference-direction", "project-reference-cycle",
        "compile-source-contained-in-project",
        "forbidden-layer-packages", "forbidden-layer-usings",
        "endpoint-does-not-construct-dbcontext"
    ]
    return {
        "status": "Failed" if diagnostics else "Passed",
        "scope": "project-reference-and-source-boundary",
        "checkedProjects": sorted(projects),
        "checkedRules": checked_rules,
        "diagnostics": sorted(set(diagnostics))
    }


CUSTOM_ROOTS = ("src/App.Domain/Custom/", "src/App.Application/Custom/",
                "src/App.Infrastructure/Custom/", "src/App.Web/Custom/", "frontend/src/Custom/")

def is_custom_source(relative):
    """Allow developer-owned source files only in explicit backend and frontend extension roots."""
    if not isinstance(relative, str) or "\\" in relative:
        return False
    parts = relative.split("/")
    return (any(relative.startswith(root) for root in CUSTOM_ROOTS)
            and all(part and not part.startswith(".") and part not in ("bin", "obj")
                    for part in parts)
            and relative.endswith((".cs", ".ts", ".tsx", ".css"))
            and not relative.lower().endswith((".g.cs", ".g.ts", ".generated.ts", ".d.ts")))


def carry_custom_source(previous, stage, project_id):
    """Carry custom source into a fresh staging directory, never edit the prior revision."""
    if previous.is_symlink() or not previous.is_dir():
        raise ValueError("Previous source must be a trusted generated directory")
    if stage.is_symlink() or not stage.is_dir():
        raise ValueError("Staging must be a regular directory")
    if stage.resolve() == previous.resolve() or stage.resolve().is_relative_to(previous.resolve()):
        raise ValueError("Staging must be outside previous source")
    actual = inventory(previous)["files"]  # rejects symlinks everywhere
    plan = json.loads((previous / "generation-plan.json").read_text(encoding="utf-8"))["plan"]
    if plan["projectId"] != project_id:
        raise ValueError("Previous source project mismatch")
    record = json.loads((previous / INVENTORY_PATH).read_text(encoding="utf-8"))
    if record.get("version") != 1 or not isinstance(record.get("files"), dict):
        raise ValueError("Unsupported source inventory")
    expected = record["files"]
    # CLI apply receipts are local publication metadata, not generator-owned source.
    actual = {path: digest for path, digest in actual.items()
              if not re.fullmatch(r"\.bf-applied-[0-9a-f]{64}\.json", path)}
    generated = {output["relativePath"].casefold() for output in plan.get("outputs", ())
                 if output["owner"] == "Generated"}

    def custom_owned(path):
        return path.casefold() not in generated and is_custom_source(path)

    if ({p: h for p, h in actual.items() if not custom_owned(p)} !=
            {p: h for p, h in expected.items() if not custom_owned(p)}):
        raise ValueError("Previous generated source differs from its inventory")
    paths = sorted(p for p in actual if custom_owned(p))
    # Preflight the complete batch, including case-insensitive collisions on macOS.
    existing = inventory(stage)["files"]
    occupied = {p.casefold() for p in existing}
    for relative in paths:
        destination = stage / relative
        parents = PurePosixPath(relative).parents
        if (relative.casefold() in occupied or destination.exists() or destination.is_symlink() or
                any(parent.as_posix().casefold() in occupied for parent in parents)):
            raise ValueError("Custom source collision: " + relative)
        occupied.add(relative.casefold())
    for relative in paths:
        data = (previous / relative).read_bytes()
        if hashlib.sha256(data).hexdigest() != actual[relative]:
            raise ValueError("Custom source changed while staging: " + relative)
        destination = stage / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        with destination.open("xb") as stream:
            stream.write(data)
    return paths


def safe_path(root, relative):
    if not isinstance(relative, str) or "\\" in relative:
        raise ValueError("Invalid output path")
    parts = PurePosixPath(relative)
    if parts.is_absolute() or not parts.parts or ".." in parts.parts:
        raise ValueError("Output path must remain inside staging")
    result = root
    for part in parts.parts:
        result = result / part
        if result.is_symlink():
            raise ValueError("Symlink in output path")
    return result

def create_solution_file(stage):
    """Create a minimal SDK-supported .slnx document without version-specific template options."""
    solution = stage / "App.slnx"
    if solution.exists() or solution.is_symlink():
        raise FileExistsError("Refusing to overwrite generated solution: " + str(solution))
    ET.ElementTree(ET.Element("Solution")).write(
        solution, encoding="utf-8", xml_declaration=True, short_empty_elements=True)
    return solution


def validate_target(target):
    if target.exists() or target.is_symlink():
        raise FileExistsError("Refusing to overwrite: " + str(target))

def validate_graph(projects, refs):
    ids = [p["projectId"] for p in projects]
    if len(set(ids)) != len(ids):
        raise ValueError("Duplicate project")
    allowed = {("Application", "Domain"), ("Infrastructure", "Domain"),
               ("Infrastructure", "Application"), ("Web", "Application"),
               ("Web", "Infrastructure")}
    pairs = [(r["fromProject"], r["toProject"]) for r in refs]
    if len(set(pairs)) != len(pairs) or any(a not in ids or b not in ids or (a, b) not in allowed for a, b in pairs):
        raise ValueError("Invalid architecture project reference")
    if set(pairs) != allowed:
        raise ValueError("Missing mandatory architecture project reference")

def write(root, path, content):
    target = safe_path(root, path)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(content, encoding="utf-8")
    return target

def planned_output(plan, generator_id, path_suffix):
    """Resolve one required output owned by a generator step from the compiled plan."""
    if not isinstance(path_suffix, str) or not path_suffix or "\\" in path_suffix:
        raise ValueError("Invalid planned output suffix")
    suffix = PurePosixPath(path_suffix)
    if suffix.is_absolute() or ".." in suffix.parts:
        raise ValueError("Invalid planned output suffix")
    matches = []
    for output in plan.get("outputs", []):
        if output.get("generatorId") != generator_id or output.get("required") is not True:
            continue
        relative = output.get("relativePath")
        if not isinstance(relative, str) or "\\" in relative:
            raise ValueError("Invalid planned output path")
        parts = PurePosixPath(relative)
        if parts.is_absolute() or not parts.parts or ".." in parts.parts:
            raise ValueError("Unsafe planned output path")
        if len(parts.parts) >= len(suffix.parts) and parts.parts[-len(suffix.parts):] == suffix.parts:
            matches.append(relative)
    if not matches:
        raise ValueError("Missing planned output: " + generator_id + "/" + path_suffix)
    if len(matches) != 1:
        raise ValueError("Ambiguous planned output: " + generator_id + "/" + path_suffix)
    return matches[0]



def add_package(project, name, version):
    tree = ET.parse(project)
    group = ET.SubElement(tree.getroot(), "ItemGroup")
    ET.SubElement(group, "PackageReference", Include=name, Version=version)
    ET.indent(tree, space="  ")
    tree.write(project, encoding="utf-8", xml_declaration=False)

def add_embedded_resource(project, include, logical_name):
    tree = ET.parse(project)
    root = tree.getroot()
    existing = [item for item in root.findall(".//EmbeddedResource") if item.get("Include") == include]
    if existing:
        raise ValueError("Embedded seed resource already declared: " + include)
    group = ET.SubElement(root, "ItemGroup")
    ET.SubElement(group, "EmbeddedResource", Include=include, LogicalName=logical_name)
    ET.indent(tree, space="  ")
    tree.write(project, encoding="utf-8", xml_declaration=False)
