using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Binds the CRM Lead CRUD slice without inferring new routes or granting workspace write access.
/// Replaces scripts/crm_lead_crud_binding.py.
/// </summary>
public static class CrmLeadCrudBinding
{
    public static readonly Dictionary<string, (string Method, string Path, string OperationId, string Grant, string[] Steps)> Specs = new(StringComparer.Ordinal)
    {
        ["CRM.LEADS.DETAIL"] = ("GET", "/api/leads/{leadId}", "crm_leads_detail", "Read", ["authorize", "query"]),
        ["CRM.LEADS.CREATE"] = ("POST", "/api/leads", "crm_leads_create", "Create", ["authorize", "validate", "create"]),
        ["CRM.LEADS.UPDATE"] = ("PUT", "/api/leads/{leadId}", "crm_leads_update", "Update", ["authorize", "validate", "update"]),
        ["CRM.LEADS.DELETE"] = ("DELETE", "/api/leads/{leadId}", "crm_leads_delete", "Delete", ["authorize", "delete"])
    };

    private static readonly Dictionary<string, string> LeadWrite = new(StringComparer.Ordinal)
    {
        ["name"] = "string",
        ["source"] = "LeadSource",
        ["amount"] = "decimal"
    };

    public static Dictionary<string, List<string>>? Bind(JsonObject ir, IReadOnlyList<JsonObject> stores)
    {
        var features = (ir["features"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(f => f["id"]!.GetValue<string>(), StringComparer.Ordinal);
        var present = Specs.Keys.Where(features.ContainsKey).ToHashSet(StringComparer.Ordinal);
        if (present.Count == 0) return null;
        if (ir["projectId"]?.GetValue<string>() != "crm" || !present.SetEquals(Specs.Keys))
            throw new InvalidOperationException("CRM Lead CRUD requires all four explicit feature declarations");
        if (!stores.Any(s => s["entity"]?.GetValue<string>() == "Lead" && s["versionProperty"]?.GetValue<string>() == "BusinessForgeWorkflowVersion"))
            throw new InvalidOperationException("CRM Lead CRUD requires the reviewed PostgreSQL row version");

        var lead = (ir["entities"] as JsonArray ?? []).OfType<JsonObject>().First(e => e["name"]!.GetValue<string>() == "Lead");
        var fields = (lead["fields"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var expectedFields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Id"] = "uuid", ["Name"] = "string", ["Status"] = "LeadStatus",
            ["Source"] = "LeadSource", ["Amount"] = "decimal", ["OwnerId"] = "uuid"
        };
        var actualFields = fields.ToDictionary(f => f["name"]!.GetValue<string>(), f => f["type"]!.GetValue<string>(), StringComparer.Ordinal);
        if (actualFields.Count != expectedFields.Count
            || actualFields.Any(kv => !expectedFields.TryGetValue(kv.Key, out var exp) || exp != kv.Value)
            || lead["primaryKey"]?.GetValue<string>() != "Id"
            || fields.Any(f => f["required"]?.GetValue<bool>() != (f["name"]!.GetValue<string>() != "OwnerId")))
            throw new InvalidOperationException("CRM Lead fields differ from the reviewed CRUD slice");

        var amount = fields.First(f => f["name"]!.GetValue<string>() == "Amount");
        if (amount["precision"]?.GetValue<int>() != 18 || amount["scale"]?.GetValue<int>() != 2)
            throw new InvalidOperationException("CRM Lead CRUD requires Decimal(18,2)");

        var related = (ir["relationships"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(r => r["from"]?.GetValue<string>() == "Lead" || r["to"]?.GetValue<string>() == "Lead").ToList();
        if (related.Count != 1 || related[0]["from"]?.GetValue<string>() != "Lead"
            || related[0]["to"]?.GetValue<string>() != "Contact" || related[0]["foreignKey"]?.GetValue<string>() != "LeadId")
            throw new InvalidOperationException("CRM Lead CRUD refuses unknown delete relationship semantics");

        var readRoles = Roles(ir, "CRM.LEADS.LIST", "List");
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (fid, (method, path, opId, grant, steps)) in Specs)
        {
            var f = features[fid];
            var api = f["api"]?.AsObject() ?? new JsonObject();
            var fSteps = (f["steps"] as JsonArray)?.Select(s => s?.GetValue<string>() ?? "").ToArray() ?? [];
            if (api["method"]?.GetValue<string>() != method || api["path"]?.GetValue<string>() != path
                || api["operationId"]?.GetValue<string>() != opId || !fSteps.SequenceEqual(steps)
                || f["implementation"]?.GetValue<string>() != "generated"
                || f["kind"]?.GetValue<string>() != (method == "GET" ? "query" : "crud")
                || f["entityId"]?.GetValue<string>() != "Lead" || f["scope"]?.GetValue<string>() != "workspace"
                || f["sideEffect"]?.GetValue<string>() != (method == "GET" ? "read" : "write"))
                throw new InvalidOperationException($"{fid}: contract does not match the reviewed CRM Lead CRUD slice");

            var inputs = (f["input"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            var keys = new Dictionary<string, string>(StringComparer.Ordinal);
            if (method != "POST") keys["leadId"] = "uuid";
            if (method is "POST" or "PUT") foreach (var kv in LeadWrite) keys[kv.Key] = kv.Value;

            if (inputs.Count != keys.Count
                || inputs.Any(x => !keys.TryGetValue(x["name"]!.GetValue<string>(), out var tr) || tr != x["typeRef"]?.GetValue<string>())
                || inputs.Any(x => x["required"]?.GetValue<bool>() != true || x["collection"]?.GetValue<bool>() == true))
                throw new InvalidOperationException($"{fid}: request would expose unknown or reserved input fields");

            var outputs = (f["output"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            if ((method == "DELETE" && outputs.Count > 0)
                || (method != "DELETE" && (outputs.Count != 1 || outputs[0]["typeRef"]?.GetValue<string>() != "Lead"
                    || outputs[0]["required"]?.GetValue<bool>() != true || outputs[0]["collection"]?.GetValue<bool>() == true)))
                throw new InvalidOperationException($"{fid}: invalid response contract");

            var roles = Roles(ir, fid, grant);
            if (roles.Count == 0 || roles.Any(r => !readRoles.Contains(r)))
                throw new InvalidOperationException($"{fid}: explicit workspace grants and companion list access are required");
            result[grant] = roles;
        }

        foreach (var grant in new[] { "Update", "Delete" })
        {
            if (result[grant].Any(r => !result["Read"].Contains(r)))
                throw new InvalidOperationException($"CRM Lead {grant} requires companion detail access for If-Match");
        }

        var sources = (ir["types"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(t => t["name"]?.GetValue<string>() == "LeadSource" && t["kind"]?.GetValue<string>() == "constants");
        var vals = (sources?["values"] as JsonArray)?.Select(v =>
            v is JsonObject vo ? (vo["wireValue"]?.GetValue<string>() ?? vo["name"]?.GetValue<string>() ?? "") : (v?.GetValue<string>() ?? ""))
            .Where(s => s.Length > 0).ToList() ?? [];
        if (vals.Count == 0) throw new InvalidOperationException("CRM Lead CRUD requires the declared Source constants");
        result["sources"] = vals;
        return result;
    }

    private static List<string> Roles(JsonObject ir, string fid, string action) =>
        (ir["permissions"] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany(m => (m["grants"] as JsonArray ?? []).OfType<JsonObject>()
                .Where(g => g["featureId"]?.GetValue<string>() == fid && g["action"]?.GetValue<string>() == action && g["scopeKind"]?.GetValue<string>() == "workspace")
                .Select(_ => m["roleId"]!.GetValue<string>()))
            .Distinct(StringComparer.Ordinal).OrderBy(r => r, StringComparer.Ordinal).ToList();

    public static string Emit(Dictionary<string, List<string>> bindings, string repoRoot)
    {
        var source = File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/CrmLeadCrudEndpoints.cs.txt"));
        foreach (var key in new[] { "Read", "Create", "Update", "Delete", "sources" })
        {
            var marker = $"@@{key}@@";
            var joined = string.Join(", ", bindings[key].Select(RuntimeTypes.Literal));
            source = source.Replace(marker, joined, StringComparison.Ordinal);
        }
        return source;
    }
}
