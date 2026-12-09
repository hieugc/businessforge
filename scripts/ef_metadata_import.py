"""Read an explicitly exported EF Core scalar-model snapshot; do not load the project."""
import hashlib
import json

from repository_import import bounded_file, identifier, MAX_FIELDS, MAX_SCHEMAS

FORMAT = "businessforge.ef-core-scalars/v1"
CLR_TYPES = {
    "System.Guid": "uuid", "System.String": "string", "System.Boolean": "bool",
    "System.Byte": "byte", "System.Int16": "short", "System.Int32": "int", "System.Int64": "long",
    "System.Single": "float", "System.Double": "double", "System.Decimal": "decimal",
    "System.DateOnly": "date", "System.TimeOnly": "time", "System.DateTime": "datetime",
    "System.Byte[]": "binary",
}


def unique_members(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("EF Core metadata contains a duplicate JSON member")
        result[key] = value
    return result


def analyze_ef_metadata(checkout, relative, slug):
    path, raw = bounded_file(checkout, relative, kind="EF Core metadata", label="EF metadata JSON")
    try:
        document = json.loads(raw.decode("utf-8"), object_pairs_hook=unique_members)
    except (UnicodeDecodeError, json.JSONDecodeError, RecursionError) as error:
        raise ValueError("Expected an EF Core metadata export encoded as UTF-8 JSON") from error
    if not isinstance(document, dict) or set(document) != {"format", "entities"} or document["format"] != FORMAT:
        raise ValueError(f"Expected an explicit {FORMAT} export")
    sources = document["entities"]
    if not isinstance(sources, list) or len(sources) > MAX_SCHEMAS:
        raise ValueError("Expected bounded EF Core entity metadata")

    entities, provenance, unmapped = [], [], []
    seen = set()
    for index, source in enumerate(sources):
        pointer = f"/entities/{index}"
        if not isinstance(source, dict) or set(source) != {"name", "primaryKey", "properties", "unsupportedFacets"}:
            unmapped.append({"pointer": pointer, "reason": "INVALID_ENTITY_METADATA"})
            continue
        name = identifier(source["name"])
        if not name:
            unmapped.append({"pointer": pointer + "/name", "reason": "INVALID_ENTITY_IDENTIFIER"})
            continue
        if name.casefold() in seen:
            unmapped.append({"pointer": pointer + "/name", "reason": "DUPLICATE_ENTITY_IDENTIFIER"})
            entities, provenance = [], []
            break  # Do not silently choose a winner when the same identity was exported twice.
        seen.add(name.casefold())
        facets = source["unsupportedFacets"]
        if facets != []:
            unmapped.append({"pointer": pointer + "/unsupportedFacets", "reason": "UNSUPPORTED_EF_MODEL_FACETS"})
            continue
        properties = source["properties"]
        keys = source["primaryKey"]
        if not isinstance(properties, list) or not properties or len(properties) > MAX_FIELDS:
            unmapped.append({"pointer": pointer + "/properties", "reason": "INVALID_OR_UNBOUNDED_PROPERTIES"})
            continue
        if not isinstance(keys, list) or len(keys) != 1 or not isinstance(keys[0], str):
            unmapped.append({"pointer": pointer + "/primaryKey", "reason": "KEYLESS_OR_COMPOSITE_KEY"})
            continue
        fields, mapped, field_names = [], [], set()
        for offset, prop in enumerate(properties):
            prop_pointer = f"{pointer}/properties/{offset}"
            field = map_property(prop, name, field_names)
            if field is None:
                unmapped.append({"pointer": prop_pointer, "reason": "UNSUPPORTED_OR_DUPLICATE_EF_PROPERTY"})
                continue
            field_names.add(field["name"].casefold())
            fields.append(field)
            mapped.append({"field": field["name"], "pointer": prop_pointer, "sourceName": prop["name"]})
        key = next((field for field, original in zip(fields, mapped)
                    if original["sourceName"] == keys[0] and field["required"]), None)
        if len(fields) != len(properties) or key is None:
            unmapped.append({"pointer": pointer, "reason": "ENTITY_NOT_PROJECTED_DUE_TO_UNMAPPED_PROPERTY_OR_KEY"})
            continue
        entities.append({"name": name, "primaryKey": key["name"], "fields": fields})
        provenance.append({"entity": name, "sourceName": source["name"], "pointer": pointer,
                           "primaryKeyPointer": pointer + "/primaryKey/0", "fields": mapped})

    manifest = {"schemaVersion": "1.0", "project": slug, "entities": entities, "types": [],
                "relationships": [], "features": [], "workflows": [], "rules": [], "roles": [], "grants": []}
    return {"source": path, "sourceSha256": hashlib.sha256(raw).hexdigest(), "manifest": manifest,
            "provenance": provenance, "unmapped": unmapped,
            "unsupported": ["EF relationships", "EF table/column mappings", "Database constraints and defaults",
                            "EF converters, shadow/complex properties and ownership", "Business logic"]}


def map_property(prop, entity_name, seen):
    if not isinstance(prop, dict) or set(prop) != {"name", "clrType", "nullable"}:
        return None
    name = identifier(prop["name"])
    if not name or name.casefold() in seen or name.casefold() == entity_name.casefold():
        return None
    kind = CLR_TYPES.get(prop["clrType"]) if isinstance(prop["clrType"], str) else None
    if not kind or type(prop["nullable"]) is not bool:
        return None
    return {"name": name, "type": kind, "required": not prop["nullable"]}
