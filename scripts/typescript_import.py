"""Project explicitly selected, standalone TypeScript interfaces without executing source."""
import hashlib
import re

from repository_import import bounded_file, identifier, MAX_FIELDS, MAX_SCHEMAS

HEADER = re.compile(r"export\s+(?:declare\s+)?interface\s+([A-Za-z][A-Za-z0-9_]{0,79})\s*\{")
FIELD = re.compile(r"(readonly\s+)?([A-Za-z][A-Za-z0-9_]{0,79})(\?)?\s*:\s*(string|boolean|number);")
# Do not strip block comments or evaluate imports: anything outside this grammar is explicit diagnostic.


def analyze_typescript(checkout, relative, slug):
    path, raw = bounded_file(checkout, relative, suffix=".ts", kind="TypeScript declarations", label="TypeScript")
    try:
        lines = raw.decode("utf-8").splitlines()
    except UnicodeDecodeError as error:
        raise ValueError("Expected TypeScript declarations encoded as UTF-8") from error

    entities, provenance, unmapped = [], [], []
    seen_entities = set()
    declaration = None
    declarations = 0
    invalid_source = False
    for line_number, line in enumerate(lines, 1):
        line = line.strip()
        if not line or line.startswith("//"):
            continue
        location = {"line": line_number}
        if declaration is None:
            match = HEADER.fullmatch(line)
            if not match:
                unmapped.append({**location, "reason": "UNSUPPORTED_TOP_LEVEL_DECLARATION"})
                invalid_source = True
                # Do not recover past unknown multiline syntax such as a template literal or comment.
                break
            declarations += 1
            if declarations > MAX_SCHEMAS:
                raise ValueError("Too many TypeScript declarations")
            wire_name = match.group(1)
            name = identifier(wire_name)
            duplicate = name.casefold() in seen_entities
            seen_entities.add(name.casefold())
            declaration = {"name": name, "wireName": wire_name, "line": line_number, "valid": not duplicate,
                           "fields": [], "mapped": [], "seen": set()}
            if duplicate:
                unmapped.append({**location, "reason": "DUPLICATE_INTERFACE_NAME"})
                invalid_source = True
            continue

        if line == "}":
            fields = declaration["fields"]
            if not any(field["name"] == "Id" and field["required"] and field["type"] == "string" for field in fields):
                unmapped.append({"line": declaration["line"], "reason": "REQUIRED_STRING_ID_UNMAPPED"})
                declaration["valid"] = False
            if declaration["valid"]:
                entities.append({"name": declaration["name"], "primaryKey": "Id", "fields": fields})
                provenance.append({"entity": declaration["name"], "wireName": declaration["wireName"],
                                   "line": declaration["line"], "fields": declaration["mapped"],
                                   "assumption": "Id is a candidate key; review before applying"})
            declaration = None
            continue

        match = FIELD.fullmatch(line)
        if not match:
            unmapped.append({**location, "reason": "UNSUPPORTED_INTERFACE_MEMBER"})
            invalid_source = True
            break
        readonly, wire_name, optional, ts_type = match.groups()
        name = identifier(wire_name)
        folded = name.casefold()
        if folded in declaration["seen"] or folded == declaration["name"].casefold() or readonly:
            unmapped.append({**location, "reason": "DUPLICATE_OR_READONLY_FIELD"})
            declaration["valid"] = False
            continue
        if len(declaration["fields"]) >= MAX_FIELDS:
            raise ValueError("Too many TypeScript interface fields")
        declaration["seen"].add(folded)
        # A TS number has no integer/decimal storage precision guarantee.
        kind = {"string": "string", "boolean": "bool", "number": "double"}[ts_type]
        declaration["fields"].append({"name": name, "type": kind, "required": optional is None})
        declaration["mapped"].append({**location, "field": name, "wireName": wire_name})
    if declaration is not None:
        unmapped.append({"line": declaration["line"], "reason": "UNSUPPORTED_OR_UNCLOSED_INTERFACE"})
        invalid_source = True
    if invalid_source:
        entities, provenance = [], []
    manifest = {"schemaVersion": "1.0", "project": slug, "entities": entities, "types": [],
                "relationships": [], "features": [], "workflows": [], "rules": [], "roles": [], "grants": []}
    return {"source": path, "sourceSha256": hashlib.sha256(raw).hexdigest(), "manifest": manifest,
            "provenance": provenance, "unmapped": unmapped,
            "unsupported": ["Imports", "Type aliases", "Inheritance", "Runtime behavior",
                            "Persistence constraints", "Relationship inference", "Business logic"]}
