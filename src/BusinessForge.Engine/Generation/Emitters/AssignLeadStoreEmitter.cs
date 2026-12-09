using System.Text.Json;
using System.Text.Json.Nodes;
using BusinessForge.ModelGen.Emitters;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Projects the reviewed CRM assignment transaction when contract + Postgres row version match.
/// Replaces scripts/assign_lead_store_emitter.py.
/// </summary>
public static class AssignLeadStoreEmitter
{
    private const string FeatureId = "CRM.LEADS.ASSIGN";
    private const string VersionProperty = "BusinessForgeWorkflowVersion";
    private static readonly string[] StepsA = ["authorize", "validate", "call-feature:EnsureLeadAssignable", "external-api:HRM", "save", "background:Notify"];
    private static readonly string[] StepsB = ["authorize", "validate", "check-workspace-membership", "save", "background:Notify"];

    public static string AppendAssignLeadStore(string source, JsonObject ir, JsonObject efPreview, string repoRoot)
    {
        if (ir["projectId"]?.GetValue<string>() != "crm") return source;

        var feature = (ir["features"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(f => f["id"]?.GetValue<string>() == FeatureId);
        if (feature is null
            || feature["scope"]?.GetValue<string>() != "workspace"
            || feature["sideEffect"]?.GetValue<string>() != "write"
            || feature["entityId"]?.GetValue<string>() != "Lead")
            return source;

        var steps = (feature["steps"] as JsonArray)?.Select(s => s?.GetValue<string>() ?? "").ToArray() ?? [];
        if (!steps.SequenceEqual(StepsA) && !steps.SequenceEqual(StepsB)) return source;

        var hasStore = (efPreview["workflowStores"] as JsonArray ?? []).OfType<JsonObject>()
            .Any(s => s["entity"]?.GetValue<string>() == "Lead"
                && s["key"]?.GetValue<string>() == "Id"
                && s["versionProperty"]?.GetValue<string>() == VersionProperty);
        if (!hasStore) return source;

        var lead = (ir["entities"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(e => e["name"]?.GetValue<string>() == "Lead");
        if (lead is null || lead["primaryKey"]?.GetValue<string>() != "Id") return source;

        var fields = (lead["fields"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(f => f["name"]!.GetValue<string>(), f => (f["type"]!.GetValue<string>(), f["required"]!.GetValue<bool>()), StringComparer.Ordinal);
        if (!fields.TryGetValue("Id", out var idF) || idF != ("uuid", true)
            || !fields.TryGetValue("OwnerId", out var ownerF) || ownerF != ("uuid", false)
            || !fields.TryGetValue("Amount", out var amtF) || amtF != ("decimal", true))
            return source;

        var (actions, _) = RuntimeGeneration.CompileActions(ir);
        var action = actions.FirstOrDefault(a => a["featureId"]?.GetValue<string>() == FeatureId);
        if (action is null || action["requestType"]?.GetValue<string>() != "AssignLeadRequest"
            || action["responseType"]?.GetValue<string>() != "CrmLead")
            return source;

        var inputs = (action["input"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(i => (i["name"]!.GetValue<string>(), i["type"]!.GetValue<string>()))
            .ToList();
        if (inputs.Count != 2 || inputs[0] != ("LeadId", "Guid") || inputs[1] != ("OwnerId", "Guid"))
            return source;

        var hasRule = (ir["rules"] as JsonArray ?? []).OfType<JsonObject>()
            .Any(r => r["id"]?.GetValue<string>() == "LEAD_AMOUNT_MIN"
                && r["featureId"]?.GetValue<string>() == FeatureId
                && r["fieldName"]?.GetValue<string>() == "Amount"
                && r["kind"]?.GetValue<string>() == "minimum");
        if (!hasRule) return source;

        using var irDoc = JsonDocument.Parse(ir.ToJsonString());
        var validation = BusinessValidationEmitter.EmitFromIr(irDoc.RootElement);
        if (!validation.StoredActionValidators.Any(v =>
            v.FeatureId == FeatureId && v.Method == "ValidateAssignLead" && v.RuleIds.SequenceEqual(["LEAD_AMOUNT_MIN"])))
            return source;

        var template = File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/AssignLeadPostgresStore.cs.txt"));
        return source + template.Replace("@@VERSION@@", RuntimeTypes.Literal(VersionProperty), StringComparison.Ordinal);
    }
}
