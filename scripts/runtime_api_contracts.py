"""Emit OpenAPI and TypeScript clients from compiled runtime features."""
import json
from runtime_types import identifier, literal, pascal

RESOURCE_CAPABILITIES_PATH = "/api/_businessforge/resource-capabilities"
RESOURCE_CAPABILITIES_OPERATION = "businessforge_resource_capabilities"

def _wire_values(type_definition):
    values = []
    for value in type_definition.get("values", []):
        if isinstance(value, dict):
            if "wireValue" in value:
                value = value["wireValue"]
            elif "name" in value:
                value = value["name"]
            else:
                raise ValueError("Unsupported generated type value")
        values.append(value)
    return values


def openapi_schema(type_ref, ir):
    primitive = {
        "uuid":{"type":"string","format":"uuid"}, "string":{"type":"string"},
        "bool":{"type":"boolean"}, "byte":{"type":"integer","format":"int32"},
        "short":{"type":"integer","format":"int32"}, "int":{"type":"integer","format":"int32"},
        "long":{"type":"integer","format":"int64"}, "float":{"type":"number","format":"float"},
        "double":{"type":"number","format":"double"}, "decimal":{"type":"number"},
        "date":{"type":"string","format":"date"}, "time":{"type":"string","format":"time"},
        "datetime":{"type":"string","format":"date-time"}, "bytes":{"type":"string","format":"byte"}
    }
    if type_ref in primitive:
        return primitive[type_ref]
    entity_names = {item["name"] for item in ir.get("entities", [])}
    if type_ref in entity_names:
        return {"$ref":"#/components/schemas/" + pascal(ir["projectId"]) + identifier(type_ref)}
    for item in ir.get("types", []):
        if item["name"] != type_ref:
            continue
        kind = item.get("kind")
        if kind in ("enum", "constants"):
            values = _wire_values(item)
            if not values or not all(isinstance(value, str) for value in values):
                raise ValueError("Unsupported OpenAPI literal type: " + str(type_ref))
            return {"type":"string","enum":values}
        if kind in ("recordStruct", "class", "lookup"):
            base_type = item.get("baseType")
            if not isinstance(base_type, str):
                raise ValueError("Unsupported OpenAPI backing type: " + str(type_ref))
            return openapi_schema(base_type, ir)
    raise ValueError("Unknown OpenAPI type: " + str(type_ref))


def emit_openapi_spec(ir, queries, details=()):
    prefix = pascal(ir["projectId"])
    schemas = {}
    for entity in sorted(ir.get("entities", []), key=lambda item:item["name"]):
        properties, required = {}, []
        for field in sorted(entity["fields"], key=lambda item:item["name"]):
            name = field["name"]
            schema = openapi_schema(field["type"], ir)
            if field.get("collection"):
                schema = {"type":"array","items":schema}
            if not field.get("required"):
                schema = {"anyOf":[schema,{"type":"null"}]}
            properties[name[0].lower()+name[1:]] = schema
            if field.get("required"):
                required.append(name[0].lower()+name[1:])
        schemas[prefix+identifier(entity["name"])] = {
            "type":"object","additionalProperties":False,
            "properties":properties,"required":required
        }
        schemas["Page"+prefix+identifier(entity["name"])] = {
            "type":"object","additionalProperties":False,
            "properties":{
                "items":{"type":"array","items":{"$ref":"#/components/schemas/"+prefix+identifier(entity["name"])}},
                "total":{"type":"integer","minimum":0},
                "page":{"type":"integer","minimum":1},
                "pageSize":{"type":"integer","minimum":1}
            },"required":["items","total","page","pageSize"]
        }
    paths, operations = {}, set()
    def add(path, method, operation):
        key = operation["operationId"].lower()
        if key in operations:
            raise ValueError("Duplicate OpenAPI operation ID: " + operation["operationId"])
        operations.add(key)
        item = paths.setdefault(path,{})
        if method in item:
            raise ValueError("Duplicate OpenAPI route: " + method + " " + path)
        item[method] = operation
    if queries:
        if any(item["path"].rstrip("/").lower() == RESOURCE_CAPABILITIES_PATH for item in (*queries, *details)):
            raise ValueError("Business scope uses the reserved resource capabilities route")
        schemas["BusinessForgeResourceCapabilities"] = {
            "type": "object", "additionalProperties": False,
            "required": ["workspaceId", "revision", "entries"],
            "properties": {
                "workspaceId": {"type": "string", "format": "uuid"},
                "revision": {"type": "string", "pattern": "^[a-f0-9]{64}$"},
                "entries": {"type": "array", "items": {"type": "object", "additionalProperties": False,
                    "required": ["featureId", "action", "allowed"], "properties": {
                        "featureId": {"type": "string"}, "action": {"const": "List"}, "allowed": {"const": True}
                    }}}
            }
        }
        add(RESOURCE_CAPABILITIES_PATH, "get", {
            "operationId": RESOURCE_CAPABILITIES_OPERATION,
            "summary": "List resource navigation grants for the current workspace actor",
            "security": [{"bearerAuth": []}],
            "responses": {"200": {"description": "Allowed List resources, without record data",
                "content": {"application/json": {"schema": {"$ref": "#/components/schemas/BusinessForgeResourceCapabilities"}}}},
                "401": {"description": "Authentication required"}, "403": {"description": "Workspace denied"}}
        })
    for query in queries:
        schema_name = "Page"+prefix+identifier(query["entity"])
        add(query["path"],"get",{
            "operationId":query["operationId"],"summary":query["name"],
            "security":[{"bearerAuth":[]}],
            "parameters":[
                {"name":"page","in":"query","required":False,"schema":{"type":"integer","minimum":1,"default":1}},
                {"name":"pageSize","in":"query","required":False,"schema":{"type":"integer","minimum":1,"maximum":100,"default":25}}
            ],
            "responses":{
                "200":{"description":"Page of records","content":{"application/json":{"schema":{"$ref":"#/components/schemas/"+schema_name}}}},
                "401":{"description":"Authentication required"},"403":{"description":"Permission denied"}
            }
        })
    for detail in details:
        schema_name = prefix+identifier(detail["entity"])
        parameter = detail["routeParameter"]
        add(detail["path"],"get",{
            "operationId":detail["operationId"],"summary":detail["name"],
            "security":[{"bearerAuth":[]}],
            "parameters":[{"name":parameter,"in":"path","required":True,"schema":{"type":"string","format":"uuid"}}],
            "responses":{
                "200":{"description":"Record","content":{"application/json":{"schema":{"$ref":"#/components/schemas/"+schema_name}}}},
                "401":{"description":"Authentication required"},"403":{"description":"Permission denied"},
                "404":{"description":"Record not found"}
            }
        })
    return {
        "openapi":"3.1.0",
        "info":{"title":prefix+" API","version":"1.0.0"},
        "paths":{path:paths[path] for path in sorted(paths)},
        "components":{
            "securitySchemes":{"bearerAuth":{"type":"http","scheme":"bearer","bearerFormat":"JWT"}},
            "schemas":schemas
        }
    }


def ts_type(type_ref, ir):
    primitive = {
        "uuid":"string","string":"string","bool":"boolean","byte":"number",
        "short":"number","int":"number","long":"number","float":"number",
        "double":"number","decimal":"number","date":"string","time":"string",
        "datetime":"string","bytes":"string"
    }
    if type_ref in primitive:
        return primitive[type_ref]
    for item in ir.get("types", []):
        if item["name"] != type_ref:
            continue
        kind = item.get("kind")
        if kind in ("enum", "constants"):
            values = _wire_values(item)
            if not all(isinstance(value, str) for value in values):
                raise ValueError("Unsupported TypeScript literal type: " + str(type_ref))
            return " | ".join(literal(value) for value in values) or "string"
        if kind in ("recordStruct", "class", "lookup"):
            base_type = item.get("baseType")
            if base_type not in primitive:
                raise ValueError("Unsupported TypeScript backing type: " + str(type_ref))
            return primitive[base_type]
    if any(item["name"] == type_ref for item in ir.get("entities", [])):
        return prefix_type(ir, type_ref)
    raise ValueError("Unknown TypeScript type: " + str(type_ref))


def prefix_type(ir, name):
    return pascal(ir["projectId"]) + identifier(name)


def emit_typescript_client(ir, queries, details=(), creates=(), updates=()):
    lines = [
        "// <auto-generated> BusinessForge contract-derived TypeScript API client. </auto-generated>",
        "export interface Page<T> { items: T[]; total: number; page: number; pageSize: number" + ("; canCreate?: boolean" if creates else "") + " }",
        "export interface ResourceCapabilitySnapshot {",
        "  workspaceId:string; revision:string; entries:readonly {featureId:string; action:'List'; allowed:true}[];",
        "}",
        f"export const resourceCapabilitiesPath = {json.dumps(RESOURCE_CAPABILITIES_PATH)};",
        "export class ApiError extends Error {",
        "  constructor(public readonly status: number, message: string, public readonly body: unknown) { super(message); this.name = 'ApiError'; }",
        "}", ""
    ]
    for entity in sorted(ir.get("entities", []), key=lambda item:item["name"]):
        lines.append("export interface " + prefix_type(ir,entity["name"]) + " {")
        for field in sorted(entity["fields"], key=lambda item:item["name"]):
            name = field["name"][0].lower()+field["name"][1:]
            value_type = ts_type(field["type"],ir)
            if field.get("collection"):
                value_type += "[]"
            required = bool(field.get("required"))
            if not required:
                value_type += " | null"
            optional = "" if required else "?"
            lines.append("  " + name + optional + ": " + value_type + ";")
        lines.extend(["}",""])
    lines.extend([
        "export function createApiClient(baseUrl: string, getAccessToken: () => string | null | Promise<string | null>, fetchImpl: typeof fetch = fetch) {",
        "  return {",
        "    async request<T>(path: string, init: RequestInit = {}, signal?: AbortSignal): Promise<T> {",
        "      const token = await getAccessToken();",
        "      const headers = new Headers(init.headers);",
        "      if (token) headers.set('Authorization', 'Bearer ' + token);",
        "      const response = await fetchImpl(baseUrl + path, { ...init, headers, signal: signal ?? init.signal ?? undefined, cache: 'no-store', redirect: 'error' });",
        "      if (!response.ok) {",
        "        let body: unknown = undefined;",
        "        try { body = await response.json(); } catch { /* response may be empty */ }",
        "        const title = body && typeof body === 'object' && 'title' in body ? String((body as {title:unknown}).title) : 'HTTP ' + response.status;",
        "        throw new ApiError(response.status, title, body);",
        "      }",
        "      return await response.json() as T;",
        "    }",
        "  };",
        "}",
        "",
        "export const openApiOperationIds = " + json.dumps(
            ([RESOURCE_CAPABILITIES_OPERATION] if queries else []) +
            [item["operationId"] for item in list(queries)+list(details)+list(creates)+list(updates)], ensure_ascii=True) + " as const;",
        ""
    ])
    return "\n".join(lines)
