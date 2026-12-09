using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Emits the BE-02 CRM Lead contract-first OpenAPI fixture.
/// Replaces scripts/crm_lead_crud_contract.py.
/// </summary>
public static class CrmLeadCrudContract
{
    private const string Uid = "00000000-0000-4000-8000-000000000201";
    private const string Version = "\"lead-v1-example\"";

    private static JsonObject Ref(string section, string name) =>
        new() { ["$ref"] = $"#/components/{section}/{name}" };

    private static JsonObject Content(JsonObject schema, JsonNode? example = null, string media = "application/json")
    {
        var inner = new JsonObject { ["schema"] = schema.DeepClone() };
        if (example is not null) inner["example"] = example.DeepClone();
        return new JsonObject { [media] = inner };
    }

    private static JsonObject Response(string desc, JsonObject schema, JsonNode example, bool versioned = false)
    {
        var obj = new JsonObject { ["description"] = desc, ["content"] = Content(schema, example) };
        if (versioned) obj["headers"] = new JsonObject { ["ETag"] = Ref("headers", "RecordVersion") };
        return obj;
    }

    private static JsonObject Operation(string op, string[] roles, JsonObject responses, JsonArray? parameters = null, bool write = false)
    {
        var obj = new JsonObject
        {
            ["operationId"] = $"crm_leads_{op}",
            ["security"] = new JsonArray(new JsonObject { ["bearerAuth"] = new JsonArray() }),
            ["x-businessforge-draft-workspace-roles"] = new JsonArray(roles.Select(r => JsonValue.Create(r)).ToArray())
        };
        if (parameters is not null) obj["parameters"] = parameters;
        if (write)
        {
            obj["requestBody"] = new JsonObject
            {
                ["required"] = true,
                ["content"] = Content(Ref("schemas", "LeadWrite"), new JsonObject { ["name"] = "An Nguyen", ["source"] = "Website", ["amount"] = 1250.50 })
            };
        }
        obj["responses"] = responses;
        return obj;
    }

    public static JsonObject Document(string sourceJson)
    {
        var manifest = JsonNode.Parse(sourceJson)!.AsObject();
        if (manifest["project"]?.GetValue<string>() != "crm")
            throw new InvalidOperationException("CRM Lead contract requires crm manifest");

        var entity = manifest["entities"]!.AsArray().OfType<JsonObject>().First(e => e["name"]!.GetValue<string>() == "Lead");
        var byName = entity["fields"]!.AsArray().OfType<JsonObject>().ToDictionary(f => f["name"]!.GetValue<string>(), StringComparer.Ordinal);
        var types = manifest["types"]!.AsArray().OfType<JsonObject>().ToDictionary(t => t["name"]!.GetValue<string>(), StringComparer.Ordinal);

        JsonArray CopyEnumValues(string typeName) =>
            new(types[typeName]["values"]!.AsArray().Select(v => v!.DeepClone()).ToArray());

        var writeFields = new JsonObject
        {
            ["name"] = new JsonObject { ["type"] = "string", ["minLength"] = 1, ["pattern"] = "\\S", ["description"] = "Trimmed; whitespace-only is invalid." },
            ["source"] = new JsonObject { ["type"] = "string", ["enum"] = CopyEnumValues(byName["Source"]["type"]!.GetValue<string>()) },
            ["amount"] = new JsonObject { ["type"] = "number", ["multipleOf"] = 0.01, ["description"] = "Decimal(18,2); no implicit rounding." }
        };
        var fields = new JsonObject();
        foreach (var kv in writeFields) fields[kv.Key] = kv.Value!.DeepClone();
        fields["id"] = new JsonObject { ["type"] = "string", ["format"] = "uuid", ["readOnly"] = true };
        fields["status"] = new JsonObject { ["type"] = "string", ["enum"] = CopyEnumValues(byName["Status"]["type"]!.GetValue<string>()), ["readOnly"] = true };
        fields["ownerId"] = new JsonObject { ["type"] = new JsonArray("string", "null"), ["format"] = "uuid", ["readOnly"] = true };

        JsonObject ReadEx(string name = "An Nguyen") => new()
        {
            ["id"] = Uid,
            ["name"] = name,
            ["source"] = "Website",
            ["amount"] = 1250.50,
            ["status"] = "New",
            ["ownerId"] = null
        };

        var read = Ref("schemas", "Lead");
        var key = Ref("parameters", "LeadId");
        var ifMatch = Ref("parameters", "IfMatch");

        var listResp = new JsonObject
        {
            ["200"] = Response("Lead page ordered by UUID", Ref("schemas", "LeadPage"),
                new JsonObject { ["items"] = new JsonArray(ReadEx()), ["total"] = 1, ["page"] = 1, ["pageSize"] = 25, ["canCreate"] = false }),
            ["400"] = Ref("responses", "BadInput"),
            ["401"] = Ref("responses", "Unauthorized"),
            ["403"] = Ref("responses", "Forbidden")
        };

        var createResp201 = Response("Created", read, ReadEx(), versioned: true);
        createResp201["headers"]!["Location"] = new JsonObject { ["schema"] = new JsonObject { ["type"] = "string" }, ["example"] = $"/api/leads/{Uid}" };

        var responsesObj = new JsonObject();
        foreach (var (rName, rDesc) in new[]
        {
            ("Unauthorized", "Bearer token missing or invalid."),
            ("Forbidden", "Actor lacks the required grant or belongs to another workspace."),
            ("Missing", "Lead does not exist in the authorized workspace."),
            ("BadInput", "Payload or pagination is invalid."),
            ("StaleVersion", "If-Match is not the current strong ETag."),
            ("VersionRequired", "If-Match is required."),
            ("HasContacts", "Lead has contacts; no cascade delete.")
        })
        {
            JsonNode? ex = rName == "HasContacts" ? new JsonObject { ["status"] = 409, ["code"] = "LEAD_HAS_CONTACTS" } : null;
            responsesObj[rName] = new JsonObject { ["description"] = rDesc, ["content"] = Content(Ref("schemas", "Problem"), ex, "application/problem+json") };
        }

        return new JsonObject
        {
            ["openapi"] = "3.1.0",
            ["info"] = new JsonObject
            {
                ["title"] = "BusinessForge CRM Lead CRUD (BE-02 draft)",
                ["version"] = "0.1.0-draft",
                ["description"] = "Mock/contract only. New routes and grants are not enabled by this document."
            },
            ["x-businessforge-status"] = "draft-not-implemented",
            ["paths"] = new JsonObject
            {
                ["/api/leads"] = new JsonObject
                {
                    ["get"] = Operation("list", ["Viewer", "Editor"], listResp, new JsonArray(
                        new JsonObject { ["name"] = "page", ["in"] = "query", ["schema"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 1000000, ["default"] = 1 } },
                        new JsonObject { ["name"] = "pageSize", ["in"] = "query", ["schema"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 100, ["default"] = 25 } })),
                    ["post"] = Operation("create", ["Editor"], new JsonObject
                    {
                        ["201"] = createResp201,
                        ["400"] = Ref("responses", "BadInput"),
                        ["401"] = Ref("responses", "Unauthorized"),
                        ["403"] = Ref("responses", "Forbidden")
                    }, write: true)
                },
                ["/api/leads/{leadId}"] = new JsonObject
                {
                    ["get"] = Operation("detail", ["Viewer", "Editor"], new JsonObject
                    {
                        ["200"] = Response("Current Lead", read, ReadEx(), versioned: true),
                        ["401"] = Ref("responses", "Unauthorized"),
                        ["403"] = Ref("responses", "Forbidden"),
                        ["404"] = Ref("responses", "Missing")
                    }, new JsonArray(key.DeepClone())),
                    ["put"] = Operation("update", ["Editor"], new JsonObject
                    {
                        ["200"] = Response("Updated Lead", read, ReadEx("An Nguyen – updated"), versioned: true),
                        ["400"] = Ref("responses", "BadInput"),
                        ["401"] = Ref("responses", "Unauthorized"),
                        ["403"] = Ref("responses", "Forbidden"),
                        ["404"] = Ref("responses", "Missing"),
                        ["412"] = Ref("responses", "StaleVersion"),
                        ["428"] = Ref("responses", "VersionRequired")
                    }, new JsonArray(key.DeepClone(), ifMatch.DeepClone()), write: true),
                    ["delete"] = Operation("delete", ["Editor"], new JsonObject
                    {
                        ["204"] = new JsonObject { ["description"] = "Deleted; no body." },
                        ["401"] = Ref("responses", "Unauthorized"),
                        ["403"] = Ref("responses", "Forbidden"),
                        ["404"] = Ref("responses", "Missing"),
                        ["409"] = Ref("responses", "HasContacts"),
                        ["412"] = Ref("responses", "StaleVersion"),
                        ["428"] = Ref("responses", "VersionRequired")
                    }, new JsonArray(key.DeepClone(), ifMatch.DeepClone()))
                }
            },
            ["components"] = new JsonObject
            {
                ["securitySchemes"] = new JsonObject { ["bearerAuth"] = new JsonObject { ["type"] = "http", ["scheme"] = "bearer", ["bearerFormat"] = "JWT" } },
                ["parameters"] = new JsonObject
                {
                    ["LeadId"] = new JsonObject { ["name"] = "leadId", ["in"] = "path", ["required"] = true, ["schema"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" }, ["example"] = Uid },
                    ["IfMatch"] = new JsonObject { ["name"] = "If-Match", ["in"] = "header", ["required"] = true, ["description"] = "Exact opaque strong ETag from GET/POST/PUT. Wildcard/weak tags are rejected.", ["schema"] = new JsonObject { ["type"] = "string" }, ["example"] = Version }
                },
                ["headers"] = new JsonObject
                {
                    ["RecordVersion"] = new JsonObject { ["description"] = "Opaque strong version; send unchanged in If-Match.", ["schema"] = new JsonObject { ["type"] = "string" }, ["example"] = Version }
                },
                ["schemas"] = new JsonObject
                {
                    ["Lead"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray(fields.Select(kv => JsonValue.Create(kv.Key)).ToArray()), ["properties"] = fields },
                    ["LeadWrite"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray(writeFields.Select(kv => JsonValue.Create(kv.Key)).ToArray()), ["properties"] = writeFields },
                    ["LeadPage"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["required"] = new JsonArray("items", "total", "page", "pageSize", "canCreate"),
                        ["properties"] = new JsonObject
                        {
                            ["items"] = new JsonObject { ["type"] = "array", ["items"] = read.DeepClone() },
                            ["total"] = new JsonObject { ["type"] = "integer" },
                            ["page"] = new JsonObject { ["type"] = "integer" },
                            ["pageSize"] = new JsonObject { ["type"] = "integer" },
                            ["canCreate"] = new JsonObject { ["type"] = "boolean" }
                        }
                    },
                    ["Problem"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["status"] = new JsonObject { ["type"] = "integer" },
                            ["title"] = new JsonObject { ["type"] = "string" },
                            ["code"] = new JsonObject { ["type"] = "string" },
                            ["errors"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } } },
                            ["errorCodes"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } } }
                        }
                    }
                },
                ["responses"] = responsesObj
            }
        };
    }
}
