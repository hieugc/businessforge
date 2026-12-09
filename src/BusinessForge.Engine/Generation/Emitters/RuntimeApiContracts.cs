using System.Text.Json;
using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Emits OpenAPI 3.1.0 specs and contract-derived TypeScript API clients from compiled runtime features.
/// Replaces scripts/runtime_api_contracts.py.
/// </summary>
public static class RuntimeApiContracts
{
    public const string ResourceCapabilitiesPath = "/api/_businessforge/resource-capabilities";
    public const string ResourceCapabilitiesOperation = "businessforge_resource_capabilities";

    private static readonly Dictionary<string, (string Type, string? Format)> OpenApiPrimitives = new(StringComparer.Ordinal)
    {
        ["uuid"] = ("string", "uuid"),
        ["string"] = ("string", null),
        ["bool"] = ("boolean", null),
        ["byte"] = ("integer", "int32"),
        ["short"] = ("integer", "int32"),
        ["int"] = ("integer", "int32"),
        ["long"] = ("integer", "int64"),
        ["float"] = ("number", "float"),
        ["double"] = ("number", "double"),
        ["decimal"] = ("number", null),
        ["date"] = ("string", "date"),
        ["time"] = ("string", "time"),
        ["datetime"] = ("string", "date-time"),
        ["bytes"] = ("string", "byte")
    };

    private static readonly Dictionary<string, string> TsPrimitives = new(StringComparer.Ordinal)
    {
        ["uuid"] = "string",
        ["string"] = "string",
        ["bool"] = "boolean",
        ["byte"] = "number",
        ["short"] = "number",
        ["int"] = "number",
        ["long"] = "number",
        ["float"] = "number",
        ["double"] = "number",
        ["decimal"] = "number",
        ["date"] = "string",
        ["time"] = "string",
        ["datetime"] = "string",
        ["bytes"] = "string"
    };

    private static List<string> WireValues(JsonObject typeDef)
    {
        var values = new List<string>();
        foreach (var node in typeDef["values"] as JsonArray ?? [])
        {
            if (node is JsonObject obj)
            {
                if (obj["wireValue"]?.GetValue<string>() is { } w) values.Add(w);
                else if (obj["name"]?.GetValue<string>() is { } n) values.Add(n);
                else throw new InvalidOperationException("Unsupported generated type value");
            }
            else if (node?.GetValue<string>() is { } s)
            {
                values.Add(s);
            }
            else
            {
                throw new InvalidOperationException("Unsupported generated type value");
            }
        }
        return values;
    }

    public static JsonObject OpenApiSchema(string typeRef, JsonObject ir)
    {
        if (OpenApiPrimitives.TryGetValue(typeRef, out var prim))
        {
            var obj = new JsonObject { ["type"] = prim.Type };
            if (prim.Format is not null) obj["format"] = prim.Format;
            return obj;
        }

        var entityNames = (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(e => e["name"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        if (entityNames.Contains(typeRef))
        {
            var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
            return new JsonObject { ["$ref"] = $"#/components/schemas/{prefix}{RuntimeTypes.Identifier(typeRef)}" };
        }

        foreach (var item in (ir["types"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (item["name"]?.GetValue<string>() != typeRef) continue;
            var kind = item["kind"]?.GetValue<string>();
            if (kind is "enum" or "constants")
            {
                var vals = WireValues(item);
                if (vals.Count == 0) throw new InvalidOperationException($"Unsupported OpenAPI literal type: {typeRef}");
                return new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray(vals.Select(v => JsonValue.Create(v)).ToArray())
                };
            }
            if (kind is "recordStruct" or "class" or "lookup")
            {
                var baseType = item["baseType"]?.GetValue<string>()
                    ?? throw new InvalidOperationException($"Unsupported OpenAPI backing type: {typeRef}");
                return OpenApiSchema(baseType, ir);
            }
        }
        throw new InvalidOperationException($"Unknown OpenAPI type: {typeRef}");
    }

    public static JsonObject EmitOpenApiSpec(
        JsonObject ir,
        IReadOnlyList<JsonObject> queries,
        IReadOnlyList<JsonObject>? details = null)
    {
        details ??= [];
        var prefix = RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>());
        var schemas = new JsonObject();

        foreach (var entity in (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(e => e["name"]!.GetValue<string>(), StringComparer.Ordinal))
        {
            var properties = new JsonObject();
            var required = new JsonArray();
            foreach (var field in (entity["fields"] as JsonArray ?? []).OfType<JsonObject>()
                .OrderBy(f => f["name"]!.GetValue<string>(), StringComparer.Ordinal))
            {
                var name = field["name"]!.GetValue<string>();
                var camel = char.ToLowerInvariant(name[0]) + name[1..];
                var schema = OpenApiSchema(field["type"]!.GetValue<string>(), ir);
                if (field["collection"]?.GetValue<bool>() == true)
                    schema = new JsonObject { ["type"] = "array", ["items"] = schema };
                if (field["required"]?.GetValue<bool>() != true)
                    schema = new JsonObject { ["anyOf"] = new JsonArray(schema, new JsonObject { ["type"] = "null" }) };
                else
                    required.Add(camel);
                properties[camel] = schema;
            }

            var entityKey = prefix + RuntimeTypes.Identifier(entity["name"]!.GetValue<string>());
            schemas[entityKey] = new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = properties,
                ["required"] = required
            };
            schemas["Page" + entityKey] = new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = new JsonObject
                {
                    ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["$ref"] = $"#/components/schemas/{entityKey}" } },
                    ["total"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0 },
                    ["page"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1 },
                    ["pageSize"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1 }
                },
                ["required"] = new JsonArray("items", "total", "page", "pageSize")
            };
        }

        var paths = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var operations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddOp(string path, string method, JsonObject op)
        {
            var opId = op["operationId"]!.GetValue<string>();
            if (!operations.Add(opId)) throw new InvalidOperationException($"Duplicate OpenAPI operation ID: {opId}");
            if (!paths.TryGetValue(path, out var pathItem))
            {
                pathItem = new JsonObject();
                paths[path] = pathItem;
            }
            if (pathItem.ContainsKey(method)) throw new InvalidOperationException($"Duplicate OpenAPI route: {method} {path}");
            pathItem[method] = op;
        }

        if (queries.Count > 0)
        {
            if (queries.Concat(details).Any(i => i["path"]!.GetValue<string>().TrimEnd('/').Equals(ResourceCapabilitiesPath, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Business scope uses the reserved resource capabilities route");

            schemas["BusinessForgeResourceCapabilities"] = new JsonObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["required"] = new JsonArray("workspaceId", "revision", "entries"),
                ["properties"] = new JsonObject
                {
                    ["workspaceId"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" },
                    ["revision"] = new JsonObject { ["type"] = "string", ["pattern"] = "^[a-f0-9]{64}$" },
                    ["entries"] = new JsonObject
                    {
                        ["type"] = "array",
                        ["items"] = new JsonObject
                        {
                            ["type"] = "object",
                            ["additionalProperties"] = false,
                            ["required"] = new JsonArray("featureId", "action", "allowed"),
                            ["properties"] = new JsonObject
                            {
                                ["featureId"] = new JsonObject { ["type"] = "string" },
                                ["action"] = new JsonObject { ["const"] = "List" },
                                ["allowed"] = new JsonObject { ["const"] = true }
                            }
                        }
                    }
                }
            };

            AddOp(ResourceCapabilitiesPath, "get", new JsonObject
            {
                ["operationId"] = ResourceCapabilitiesOperation,
                ["summary"] = "List resource navigation grants for the current workspace actor",
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["responses"] = new JsonObject
                {
                    ["200"] = new JsonObject
                    {
                        ["description"] = "Allowed List resources, without record data",
                        ["content"] = new JsonObject { ["application/json"] = new JsonObject { ["schema"] = new JsonObject { ["$ref"] = "#/components/schemas/BusinessForgeResourceCapabilities" } } }
                    },
                    ["401"] = new JsonObject { ["description"] = "Authentication required" },
                    ["403"] = new JsonObject { ["description"] = "Workspace denied" }
                }
            });
        }

        foreach (var q in queries)
        {
            var schemaName = "Page" + prefix + RuntimeTypes.Identifier(q["entity"]!.GetValue<string>());
            AddOp(q["path"]!.GetValue<string>(), "get", new JsonObject
            {
                ["operationId"] = q["operationId"]!.GetValue<string>(),
                ["summary"] = q["name"]!.GetValue<string>(),
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["parameters"] = new JsonArray(
                    new JsonObject { ["name"] = "page", ["in"] = "query", ["required"] = false, ["schema"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["default"] = 1 } },
                    new JsonObject { ["name"] = "pageSize", ["in"] = "query", ["required"] = false, ["schema"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 100, ["default"] = 25 } }),
                ["responses"] = new JsonObject
                {
                    ["200"] = new JsonObject { ["description"] = "Page of records", ["content"] = new JsonObject { ["application/json"] = new JsonObject { ["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/{schemaName}" } } } },
                    ["401"] = new JsonObject { ["description"] = "Authentication required" },
                    ["403"] = new JsonObject { ["description"] = "Permission denied" }
                }
            });
        }

        foreach (var d in details)
        {
            var schemaName = prefix + RuntimeTypes.Identifier(d["entity"]!.GetValue<string>());
            AddOp(d["path"]!.GetValue<string>(), "get", new JsonObject
            {
                ["operationId"] = d["operationId"]!.GetValue<string>(),
                ["summary"] = d["name"]!.GetValue<string>(),
                ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
                ["parameters"] = new JsonArray(
                    new JsonObject { ["name"] = d["routeParameter"]!.GetValue<string>(), ["in"] = "path", ["required"] = true, ["schema"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" } }),
                ["responses"] = new JsonObject
                {
                    ["200"] = new JsonObject { ["description"] = "Record", ["content"] = new JsonObject { ["application/json"] = new JsonObject { ["schema"] = new JsonObject { ["$ref"] = $"#/components/schemas/{schemaName}" } } } },
                    ["401"] = new JsonObject { ["description"] = "Authentication required" },
                    ["403"] = new JsonObject { ["description"] = "Permission denied" },
                    ["404"] = new JsonObject { ["description"] = "Record not found" }
                }
            });
        }

        var sortedPaths = new JsonObject();
        foreach (var (p, v) in paths.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            sortedPaths[p] = v;

        return new JsonObject
        {
            ["openapi"] = "3.1.0",
            ["info"] = new JsonObject { ["title"] = prefix + " API", ["version"] = "1.0.0" },
            ["paths"] = sortedPaths,
            ["components"] = new JsonObject
            {
                ["securitySchemes"] = new JsonObject { ["bearerAuth"] = new JsonObject { ["type"] = "http", ["scheme"] = "bearer", ["bearerFormat"] = "JWT" } },
                ["schemas"] = schemas
            }
        };
    }

    public static string TsType(string typeRef, JsonObject ir)
    {
        if (TsPrimitives.TryGetValue(typeRef, out var prim)) return prim;
        foreach (var item in (ir["types"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (item["name"]?.GetValue<string>() != typeRef) continue;
            var kind = item["kind"]?.GetValue<string>();
            if (kind is "enum" or "constants")
            {
                var vals = WireValues(item);
                return vals.Count > 0 ? string.Join(" | ", vals.Select(RuntimeTypes.Literal)) : "string";
            }
            if (kind is "recordStruct" or "class" or "lookup")
            {
                var baseType = item["baseType"]?.GetValue<string>() ?? "";
                if (TsPrimitives.TryGetValue(baseType, out var b)) return b;
                throw new InvalidOperationException($"Unsupported TypeScript backing type: {typeRef}");
            }
        }
        if ((ir["entities"] as JsonArray ?? []).OfType<JsonObject>().Any(e => e["name"]?.GetValue<string>() == typeRef))
            return PrefixType(ir, typeRef);
        throw new InvalidOperationException($"Unknown TypeScript type: {typeRef}");
    }

    public static string PrefixType(JsonObject ir, string name) =>
        RuntimeTypes.Pascal(ir["projectId"]!.GetValue<string>()) + RuntimeTypes.Identifier(name);

    public static string EmitTypeScriptClient(
        JsonObject ir,
        IReadOnlyList<JsonObject> queries,
        IReadOnlyList<JsonObject>? details = null,
        IReadOnlyList<JsonObject>? creates = null,
        IReadOnlyList<JsonObject>? updates = null)
    {
        details ??= [];
        creates ??= [];
        updates ??= [];

        var lines = new List<string>
        {
            "// <auto-generated> BusinessForge contract-derived TypeScript API client. </auto-generated>",
            "export interface Page<T> { items: T[]; total: number; page: number; pageSize: number" + (creates.Count > 0 ? "; canCreate?: boolean" : "") + " }",
            "export interface ResourceCapabilitySnapshot {",
            "  workspaceId:string; revision:string; entries:readonly {featureId:string; action:'List'; allowed:true}[];",
            "}",
            $"export const resourceCapabilitiesPath = {JsonSerializer.Serialize(ResourceCapabilitiesPath)};",
            "export class ApiError extends Error {",
            "  constructor(public readonly status: number, message: string, public readonly body: unknown) { super(message); this.name = 'ApiError'; }",
            "}", ""
        };

        foreach (var entity in (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(e => e["name"]!.GetValue<string>(), StringComparer.Ordinal))
        {
            lines.Add($"export interface {PrefixType(ir, entity["name"]!.GetValue<string>())} {{");
            foreach (var field in (entity["fields"] as JsonArray ?? []).OfType<JsonObject>()
                .OrderBy(f => f["name"]!.GetValue<string>(), StringComparer.Ordinal))
            {
                var name = field["name"]!.GetValue<string>();
                var camel = char.ToLowerInvariant(name[0]) + name[1..];
                var vt = TsType(field["type"]!.GetValue<string>(), ir);
                if (field["collection"]?.GetValue<bool>() == true) vt += "[]";
                var req = field["required"]?.GetValue<bool>() == true;
                if (!req) vt += " | null";
                lines.Add($"  {camel}{(req ? "" : "?")}: {vt};");
            }
            lines.Add("}");
            lines.Add("");
        }

        var opIds = (queries.Count > 0 ? new[] { ResourceCapabilitiesOperation } : Array.Empty<string>())
            .Concat(queries.Concat(details).Concat(creates).Concat(updates).Select(i => i["operationId"]!.GetValue<string>()))
            .ToArray();

        lines.AddRange([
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
            $"export const openApiOperationIds = {JsonSerializer.Serialize(opIds)} as const;",
            ""
        ]);

        return string.Join("\n", lines);
    }
}
