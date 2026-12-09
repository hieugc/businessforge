#!/usr/bin/env python3
"""Emit the BE-02 CRM Lead contract-first fixture; does not activate generated routes."""
import argparse
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ROOT / "business/projects/crm.json"
OUTPUT = ROOT / "docs/contracts/crm-lead-crud.openapi.json"
UID = "00000000-0000-4000-8000-000000000201"
VERSION = '"lead-v1-example"'
BEARER = [{"bearerAuth": []}]


def ref(section, name):
    return {"$ref": f"#/components/{section}/{name}"}


def content(schema, example=None, media="application/json"):
    return {media: {"schema": schema, **({"example": example} if example is not None else {})}}


def response(description, schema, example, *, versioned=False):
    return {"description": description, "content": content(schema, example), **(
        {"headers": {"ETag": ref("headers", "RecordVersion")}} if versioned else {})}


def errors(*items):
    return {str(status): ref("responses", name) for status, name in items}


def operation(op, roles, responses, *, parameters=(), write=False):
    return {
        "operationId": f"crm_leads_{op}",
        "security": BEARER,
        "x-businessforge-draft-workspace-roles": roles,
        **({"parameters": list(parameters)} if parameters else {}),
        **({"requestBody": {"required": True, "content": content(ref("schemas", "LeadWrite"), WRITE_EXAMPLE)}} if write else {}),
        "responses": responses,
    }


WRITE_EXAMPLE = {"name": "An Nguyen", "source": "Website", "amount": 1250.50}
READ_EXAMPLE = {"id": UID, **WRITE_EXAMPLE, "status": "New", "ownerId": None}
NEXT_EXAMPLE = {**READ_EXAMPLE, "name": "An Nguyen – updated"}


def document(source):
    manifest = json.loads(source)
    assert manifest["project"] == "crm"
    entity = next(entity for entity in manifest["entities"] if entity["name"] == "Lead")
    by_name = {item["name"]: item for item in entity["fields"]}
    assert set(by_name) == {"Id", "Name", "Status", "Source", "Amount", "OwnerId"}
    assert by_name["Id"]["type"] == by_name["OwnerId"]["type"] == "uuid"
    assert by_name["Amount"]["type"] == "decimal"
    assert (by_name["Amount"]["precision"], by_name["Amount"]["scale"]) == (18, 2)
    assert not by_name["OwnerId"]["required"]
    types = {item["name"]: item for item in manifest["types"]}
    source = {"type": "string", "enum": types[by_name["Source"]["type"]]["values"]}
    status = {"type": "string", "enum": types[by_name["Status"]["type"]]["values"], "readOnly": True}
    uuid = {"type": "string", "format": "uuid"}
    write_fields = {
        "name": {"type": "string", "minLength": 1, "pattern": r"\S", "description": "Trimmed; whitespace-only is invalid."},
        "source": source,
        "amount": {"type": "number", "multipleOf": 0.01, "description": "Decimal(18,2); no implicit rounding."},
    }
    fields = {
        **write_fields, "id": {**uuid, "readOnly": True}, "status": status,
        "ownerId": {"type": ["string", "null"], "format": "uuid", "readOnly": True},
    }
    read = ref("schemas", "Lead")
    key, if_match = ref("parameters", "LeadId"), ref("parameters", "IfMatch")
    auth_errors = ((401, "Unauthorized"), (403, "Forbidden"))
    required_version = ((412, "StaleVersion"), (428, "VersionRequired"))
    responses = dict(
        Unauthorized="Bearer token missing or invalid.",
        Forbidden="Actor lacks the required grant or belongs to another workspace.",
        Missing="Lead does not exist in the authorized workspace.",
        BadInput="Payload or pagination is invalid.",
        StaleVersion="If-Match is not the current strong ETag.",
        VersionRequired="If-Match is required.",
        HasContacts="Lead has contacts; no cascade delete.",
    )
    return {
        "openapi": "3.1.0",
        "info": {
            "title": "BusinessForge CRM Lead CRUD (BE-02 draft)", "version": "0.1.0-draft",
            "description": "Mock/contract only. New routes and grants are not enabled by this document.",
        },
        "x-businessforge-status": "draft-not-implemented",
        "paths": {
            "/api/leads": {
                "get": operation("list", ["Viewer", "Editor"], {
                    "200": response("Lead page ordered by UUID", ref("schemas", "LeadPage"),
                                    {"items": [READ_EXAMPLE], "total": 1, "page": 1, "pageSize": 25, "canCreate": False}),
                    **errors((400, "BadInput"), *auth_errors),
                  }, parameters=[
                    {"name": "page", "in": "query", "schema": {"type": "integer", "minimum": 1, "maximum": 1000000, "default": 1}},
                    {"name": "pageSize", "in": "query", "schema": {"type": "integer", "minimum": 1, "maximum": 100, "default": 25}},
                  ]),
                "post": operation("create", ["Editor"], {
                    "201": {**response("Created", read, READ_EXAMPLE, versioned=True),
                            "headers": {"ETag": ref("headers", "RecordVersion"),
                                        "Location": {"schema": {"type": "string"}, "example": f"/api/leads/{UID}"}}},
                    **errors((400, "BadInput"), *auth_errors),
                }, write=True),
            },
            "/api/leads/{leadId}": {
                "get": operation("detail", ["Viewer", "Editor"], {
                    "200": response("Current Lead", read, READ_EXAMPLE, versioned=True),
                    **errors(*auth_errors, (404, "Missing")),
                }, parameters=[key]),
                "put": operation("update", ["Editor"], {
                    "200": response("Updated Lead", read, NEXT_EXAMPLE, versioned=True),
                    **errors((400, "BadInput"), *auth_errors, (404, "Missing"), *required_version),
                }, parameters=[key, if_match], write=True),
                "delete": operation("delete", ["Editor"], {
                    "204": {"description": "Deleted; no body."},
                    **errors(*auth_errors, (404, "Missing"), (409, "HasContacts"), *required_version),
                }, parameters=[key, if_match]),
            },
        },
        "components": {
            "securitySchemes": {"bearerAuth": {"type": "http", "scheme": "bearer", "bearerFormat": "JWT"}},
            "parameters": {
                "LeadId": {"name": "leadId", "in": "path", "required": True, "schema": uuid, "example": UID},
                "IfMatch": {"name": "If-Match", "in": "header", "required": True,
                            "description": "Exact opaque strong ETag from GET/POST/PUT. Wildcard/weak tags are rejected.",
                            "schema": {"type": "string"}, "example": VERSION},
            },
            "headers": {"RecordVersion": {"description": "Opaque strong version; send unchanged in If-Match.",
                                          "schema": {"type": "string"}, "example": VERSION}},
            "schemas": {
                "Lead": {"type": "object", "additionalProperties": False, "required": list(fields), "properties": fields},
                "LeadWrite": {"type": "object", "additionalProperties": False,
                              "required": list(write_fields), "properties": write_fields},
                "LeadPage": {"type": "object", "required": ["items", "total", "page", "pageSize", "canCreate"],
                             "properties": {"items": {"type": "array", "items": read}, "total": {"type": "integer"},
                                            "page": {"type": "integer"}, "pageSize": {"type": "integer"},
                                            "canCreate": {"type": "boolean"}}},
                "Problem": {"type": "object", "properties": {
                   "status": {"type": "integer"}, "title": {"type": "string"}, "code": {"type": "string"},
                   "errors": {"type": "object", "additionalProperties": {"type": "array", "items": {"type": "string"}}},
                   "errorCodes": {"type": "object", "additionalProperties": {"type": "array", "items": {"type": "string"}}},
                }},
            },
            "responses": {name: {"description": description,
                                "content": content(ref("schemas", "Problem"),
                                                   {"status": 409, "code": "LEAD_HAS_CONTACTS"} if name == "HasContacts" else None,
                                                   "application/problem+json")}
                          for name, description in responses.items()},
        },
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    raw = MANIFEST.read_bytes()
    spec = document(raw)
    spec["x-businessforge-manifest-sha256"] = hashlib.sha256(raw).hexdigest()
    formatted = json.dumps(spec, ensure_ascii=False, indent=2) + "\n"
    if args.check:
        if not OUTPUT.is_file() or OUTPUT.read_text() != formatted:
            raise SystemExit("CRM Lead contract draft differs from its canonical inputs")
    else:
        OUTPUT.write_text(formatted, encoding="utf-8")
    print(f"BE-02 mock contract {'checked' if args.check else 'written'}: {OUTPUT.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
