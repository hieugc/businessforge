"""Generation artifact contracts: reference lookup data, ownership, and project graph."""
import hashlib
import json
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
    known = {p.resolve():name for name,p in projects.items()}
    expected = {(r["fromProject"],r["toProject"]) for r in references}
    actual, diagnostics = set(), []
    for name, path in projects.items():
        if not path.resolve().is_relative_to(root) or path.is_symlink():
            diagnostics.append("unsafe-project:"+name)
            continue
        xml = ET.parse(path).getroot()
        for ref in xml.findall(".//ProjectReference"):
            target = (path.parent / ref.attrib["Include"].replace("\\","/")).resolve()
            if target not in known:
                diagnostics.append("unresolved-reference:"+name)
                continue
            pair = (name,known[target])
            if pair in actual:
                diagnostics.append("duplicate-reference:"+":".join(pair))
            actual.add(pair)
    diagnostics += ["unexpected-reference:"+":".join(p) for p in sorted(actual-expected)]
    diagnostics += ["missing-reference:"+":".join(p) for p in sorted(expected-actual)]
    return {"status":"Failed" if diagnostics else "Passed","scope":"direct-project-references",
            "diagnostics":diagnostics}
