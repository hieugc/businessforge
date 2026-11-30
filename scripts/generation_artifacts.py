"""Generation artifact contracts: reference lookup data, ownership, and project graph."""
import hashlib
import json
import re
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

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

def check_layout(root, projects, references):
    root = root.resolve()
    known = {p.resolve(): name for name, p in projects.items()}
    expected = {(r["fromProject"], r["toProject"]) for r in references}
    actual, diagnostics = set(), []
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
            xml = ET.parse(path).getroot()
        except ET.ParseError:
            diagnostics.append("invalid-project-xml:" + name)
            continue
        for ref in xml.findall(".//ProjectReference"):
            include = ref.attrib.get("Include", "")
            target = (path.parent / include.replace("\\", "/")).resolve()
            if target not in known:
                diagnostics.append("unresolved-reference:" + name)
                continue
            pair = (name, known[target])
            if pair in actual:
                diagnostics.append("duplicate-reference:" + ":".join(pair))
            actual.add(pair)
        for package in xml.findall(".//PackageReference"):
            package_name = package.attrib.get("Include") or package.attrib.get("Update") or ""
            if any(package_name == prefix or package_name.startswith(prefix + ".")
                   for prefix in forbidden_packages.get(name, ())):
                diagnostics.append("forbidden-package:" + name + ":" + package_name)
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
        "project-reference-direction", "project-reference-cycle",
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
    if ({p: h for p, h in actual.items() if not is_custom_source(p)} !=
            {p: h for p, h in expected.items() if not is_custom_source(p)}):
        raise ValueError("Previous generated source differs from its inventory")
    paths = sorted(p for p in actual if is_custom_source(p))
    # Preflight the complete batch, including case-insensitive collisions on macOS.
    existing = inventory(stage)["files"]
    occupied = {p.casefold() for p in existing}
    for relative in paths:
        destination = stage / relative
        if relative.casefold() in occupied or destination.exists() or destination.is_symlink():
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
