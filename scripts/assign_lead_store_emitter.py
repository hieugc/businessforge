"""Project the reviewed CRM assignment transaction, never an HTTP or DI activation."""
from pathlib import Path

from runtime_types import literal
from runtime_generation import compile_actions, emit_validation_code

_FEATURE = "CRM.LEADS.ASSIGN"
_VERSION = "BusinessForgeWorkflowVersion"
_STEPS = ["authorize", "validate", "call-feature:EnsureLeadAssignable", "external-api:HRM", "save", "background:Notify"]
WORKSPACE_STEPS = ["authorize", "validate", "check-workspace-membership", "save", "background:Notify"]
_TEMPLATE = Path(__file__).resolve().parents[1] / (
    "src/BusinessForge.ModelGen/templates/backend/AssignLeadPostgresStore.cs.txt"
)


def append_assign_lead_store(source, ir, ef_preview):
    """Emit only for the reviewed contract and a proven PostgreSQL row version."""
    if ir["projectId"] != "crm":
        return source
    feature = next((item for item in ir["features"] if item["id"] == _FEATURE), None)
    if not feature or (feature.get("scope"), feature.get("sideEffect"), feature.get("entityId")) != (
        "workspace", "write", "Lead"
    ) or feature.get("steps") not in (_STEPS, WORKSPACE_STEPS):
        return source
    if not any((store.get("entity"), store.get("key"), store.get("versionProperty")) ==
               ("Lead", "Id", _VERSION) for store in ef_preview.get("workflowStores", [])):
        return source
    lead = next((entity for entity in ir["entities"] if entity["name"] == "Lead"), None)
    fields = {f["name"]: (f["type"], f["required"]) for f in lead["fields"]} if lead else {}
    if not lead or lead.get("primaryKey") != "Id" or any(fields.get(key) != value for key, value in {
        "Id": ("uuid", True), "OwnerId": ("uuid", False), "Amount": ("decimal", True),
    }.items()):
        return source
    actions, _ = compile_actions(ir)
    action = next((item for item in actions if item["featureId"] == _FEATURE), None)
    if not action or (action["requestType"], action["responseType"], action["input"]) != (
        "AssignLeadRequest", "CrmLead", [{"name": "LeadId", "type": "Guid"}, {"name": "OwnerId", "type": "Guid"}]
    ):
        return source
    if not any(rule.get("id") == "LEAD_AMOUNT_MIN" and rule.get("featureId") == _FEATURE
               and rule.get("fieldName") == "Amount" and rule.get("kind") == "minimum" for rule in ir["rules"]):
        return source
    if not any(item["featureId"] == _FEATURE and item["method"] == "ValidateAssignLead"
               and item["ruleIds"] == ["LEAD_AMOUNT_MIN"]
               for item in emit_validation_code(ir)["storedActionValidators"]):
        return source
    return source + _TEMPLATE.read_text(encoding="utf-8").replace("@@VERSION@@", literal(_VERSION))
