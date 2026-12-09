"""Read-only, conservative projection from trusted local checkout metadata."""
import hashlib
import json
import os
import re
from pathlib import Path

IDENTIFIER = re.compile(r"[A-Za-z][A-Za-z0-9_]{0,79}\Z")
IGNORED = {".git", "node_modules", ".venv", "bin", "obj", "dist", "vendor"}
MAX_ENTRIES = 2000
MAX_SPEC_SIZE = 4 * 1024 * 1024
MAX_SCHEMAS = 160
MAX_FIELDS = 120


def bounded_file(checkout, relative, *, suffix=".json", kind="OpenAPI document", label="JSON"):
    relative = Path(relative)
    if relative.is_absolute() or not relative.parts or ".." in relative.parts or relative.suffix != suffix:
        raise ValueError(f"Select a relative {label} file within the checkout")
    file = checkout
    for part in relative.parts:
        if part in IGNORED:
            raise ValueError("Checkout metadata cannot come from an ignored directory")
        file /= part
        if file.is_symlink():
            raise ValueError("Symbolic links are not allowed in checkout metadata paths")
    if not file.is_file() or not file.resolve(strict=True).is_relative_to(checkout):
        raise ValueError("Checkout metadata file does not exist")
    with file.open("rb") as stream:
        buffer = stream.read(MAX_SPEC_SIZE + 1)
    if len(buffer) > MAX_SPEC_SIZE:
        raise ValueError(f"{kind} exceeds the 4 MiB import limit")
    return file.relative_to(checkout).as_posix(), buffer


def detect_metadata(checkout):
    found = {"openApi": [], "ef": [], "typescript": []}
    pending = [(checkout, 0)]
    count = 0
    truncated = False
    while pending:
        directory, depth = pending.pop()
        with os.scandir(directory) as entries:
            batch = []
            for entry in entries:
                if count >= MAX_ENTRIES:
                    return {k: sorted(v) for k, v in found.items()}, True
                count += 1
                batch.append(entry)
        for entry in sorted(batch, key=lambda item: item.name):
            name = entry.name.lower()
            if entry.name in IGNORED or entry.name.startswith(".") or entry.is_symlink():
                continue
            path = Path(entry.path)
            if entry.is_dir(follow_symlinks=False):
                if depth < 6:
                    pending.append((path, depth + 1))
                else:
                    truncated = True
                continue
            if not entry.is_file(follow_symlinks=False):
                continue
            rel = path.relative_to(checkout).as_posix()
            if name.endswith(".json") and (name.startswith("openapi") or name.startswith("swagger")):
                found["openApi"].append(rel)
            elif name.endswith(("dbcontext.cs", "modelsnapshot.cs", "context.g.cs")):
                found["ef"].append(rel)
            elif name.endswith((".d.ts", ".generated.ts", ".model.ts", ".models.ts", ".types.ts")):
                found["typescript"].append(rel)
    return {k: sorted(v) for k, v in found.items()}, truncated


def identifier(value):
    return value[0].upper() + value[1:] if isinstance(value, str) and IDENTIFIER.fullmatch(value) else None


def scalar_type(definition):
    if not isinstance(definition, dict) or not set(definition).issubset(
            {"type", "format", "nullable", "title", "description", "example", "examples"}):
        return None, False
    kind = definition.get("type")
    nullable = definition.get("nullable") is True
    if isinstance(kind, list) and len(kind) == 2 and "null" in kind:
        kind = next((item for item in kind if item != "null"), None)
        nullable = True
    if not isinstance(kind, str):
        return None, nullable
    fmt = definition.get("format")
    if fmt is not None and not isinstance(fmt, str):
        return None, nullable
    return {
        ("string", None): "string", ("string", "uuid"): "uuid", ("string", "date"): "date",
        ("string", "date-time"): "datetime", ("boolean", None): "bool", ("integer", None): "int",
        ("integer", "int32"): "int", ("integer", "int64"): "long",
        ("number", None): "double", ("number", "double"): "double", ("number", "float"): "float",
    }.get((kind, fmt)), nullable


def pointer(value):
    return value.replace("~", "~0").replace("/", "~1")


def analyze_openapi(checkout, relative, slug):
    path, raw = bounded_file(checkout, relative)
    try:
        spec = json.loads(raw.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError, RecursionError) as error:
        raise ValueError("Expected an OpenAPI 3 JSON document encoded as UTF-8") from error
    if not isinstance(spec, dict) or not isinstance(spec.get("openapi"), str) or not re.match(r"3\.[01]\.", spec["openapi"]):
        raise ValueError("Only OpenAPI 3.0/3.1 JSON documents are supported")
    components = spec.get("components")
    schemas = components.get("schemas") if isinstance(components, dict) else None
    if not isinstance(schemas, dict) or len(schemas) > MAX_SCHEMAS:
        raise ValueError("Expected bounded components.schemas in OpenAPI")
    entities, unmapped, provenance = [], [], []
    emitted = set()
    for schema_name, schema in sorted(schemas.items()):
        base = "/components/schemas/" + pointer(schema_name)
        name = identifier(schema_name)
        if not name or name.casefold() in emitted:
            unmapped.append({"pointer": base, "reason": "INVALID_OR_DUPLICATE_ENTITY_NAME"})
            continue
        if (not isinstance(schema, dict) or not set(schema).issubset(
                {"type", "properties", "required", "title", "description", "additionalProperties", "example", "examples"})
                or schema.get("type") != "object" or not isinstance(schema.get("properties"), dict)):
            unmapped.append({"pointer": base, "reason": "UNSUPPORTED_SCHEMA_OR_REFERENCE"})
            continue
        required = schema.get("required", [])
        props = schema["properties"]
        if (len(props) > MAX_FIELDS or not isinstance(required, list) or
                any(not isinstance(item, str) or item not in props for item in required)):
            unmapped.append({"pointer": base, "reason": "INVALID_OR_TOO_LARGE_PROPERTY_LIST"})
            continue
        fields, mapped, missing_required, names = [], [], False, set()
        for wire, value in sorted(props.items()):
            src = base + "/properties/" + pointer(wire)
            field = identifier(wire)
            ftype, nullable = scalar_type(value)
            if not field or not ftype or field.casefold() in names or field == name:
                unmapped.append({"pointer": src, "reason": "UNSUPPORTED_OR_DUPLICATE_PROPERTY"})
                missing_required |= wire in required
                continue
            if wire in required and nullable:
                unmapped.append({"pointer": src, "reason": "JSON_PRESENCE_AND_NULLABILITY_NOT_EQUIVALENT"})
                missing_required = True
                continue
            fields.append({"name": field, "type": ftype, "required": wire in required})
            mapped.append({"field": field, "pointer": src, "wireName": wire})
            names.add(field.casefold())
        if missing_required or not any(f["name"] == "Id" and f["required"] and f["type"] in ("uuid", "int", "long") for f in fields):
            unmapped.append({"pointer": base, "reason": "REQUIRED_PROPERTY_OR_CONVENTIONAL_KEY_UNMAPPED"})
            continue
        emitted.add(name.casefold())
        entities.append({"name": name, "primaryKey": "Id", "fields": fields})
        provenance.append({"entity": name, "pointer": base, "fields": mapped,
                           "assumption": "Id is a candidate key; review before applying"})
    manifest = {"schemaVersion": "1.0", "project": slug, "entities": entities, "types": [],
                "relationships": [], "features": [], "workflows": [], "rules": [], "roles": [], "grants": []}
    return {"source": path, "sourceSha256": hashlib.sha256(raw).hexdigest(),
            "manifest": manifest, "provenance": provenance, "unmapped": unmapped,
            "unsupported": ["Routes", "Authorization", "EF mappings", "TypeScript semantics",
                            "Relationships", "Business logic", "Reference resolution"]}
