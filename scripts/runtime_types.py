"""Shared naming and C# type mapping for generated runtime code."""
import json
import re

def identifier(value):
    if not isinstance(value, str) or not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", value):
        raise ValueError("Invalid generated identifier")
    return value

def literal(value):
    return json.dumps(value, ensure_ascii=True)


def pascal(value):
    identifier(value)
    return value[0].upper() + value[1:]


def csharp_type(type_ref, ir):
    primitive = {
        "uuid":"Guid", "string":"string", "bool":"bool", "byte":"byte",
        "short":"short", "int":"int", "long":"long", "float":"float",
        "double":"double", "decimal":"decimal", "date":"DateOnly",
        "time":"TimeOnly", "datetime":"DateTimeOffset", "bytes":"byte[]"
    }
    if type_ref in primitive:
        return primitive[type_ref]
    known = {item["name"] for item in ir.get("types", [])}
    known.update(item["name"] for item in ir.get("entities", []))
    if type_ref in known:
        return pascal(ir["projectId"]) + identifier(type_ref)
    raise ValueError("Unknown generated type: " + str(type_ref))
