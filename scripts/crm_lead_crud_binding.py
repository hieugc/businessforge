"""Bind the CRM Lead CRUD slice without inferring new routes or granting workspace write access."""
from pathlib import Path

from runtime_types import literal

SPECS = {
    "CRM.LEADS.DETAIL": ("GET", "/api/leads/{leadId}", "crm_leads_detail", "Read", ["authorize", "query"]),
    "CRM.LEADS.CREATE": ("POST", "/api/leads", "crm_leads_create", "Create", ["authorize", "validate", "create"]),
    "CRM.LEADS.UPDATE": ("PUT", "/api/leads/{leadId}", "crm_leads_update", "Update", ["authorize", "validate", "update"]),
    "CRM.LEADS.DELETE": ("DELETE", "/api/leads/{leadId}", "crm_leads_delete", "Delete", ["authorize", "delete"]),
}
LEAD_WRITE = {"name": "string", "source": "LeadSource", "amount": "decimal"}
TEMPLATE = Path(__file__).resolve().parents[1] / (
    "src/BusinessForge.ModelGen/templates/backend/CrmLeadCrudEndpoints.cs.txt")


def bind(ir, stores):
    features = {item["id"]: item for item in ir["features"]}
    present = set(features) & set(SPECS)
    if not present:
        return None
    if ir["projectId"] != "crm" or present != set(SPECS):
        raise ValueError("CRM Lead CRUD requires all four explicit feature declarations")
    if not any(store.get("entity") == "Lead" and store.get("versionProperty") == "BusinessForgeWorkflowVersion" for store in stores):
        raise ValueError("CRM Lead CRUD requires the reviewed PostgreSQL row version")
    lead = next(entity for entity in ir["entities"] if entity["name"] == "Lead")
    expected_fields = {"Id": "uuid", "Name": "string", "Status": "LeadStatus", "Source": "LeadSource",
                       "Amount": "decimal", "OwnerId": "uuid"}
    if ({field["name"]: field["type"] for field in lead["fields"]} != expected_fields
            or lead["primaryKey"] != "Id"
            or any(field["required"] != (field["name"] != "OwnerId") for field in lead["fields"])):
        raise ValueError("CRM Lead fields differ from the reviewed CRUD slice")
    amount = next(field for field in lead["fields"] if field["name"] == "Amount")
    if (amount.get("precision"), amount.get("scale")) != (18, 2):
        raise ValueError("CRM Lead CRUD requires Decimal(18,2)")
    related = [edge for edge in ir.get("relationships", []) if "Lead" in (edge["from"], edge["to"])]
    if (len(related) != 1 or related[0]["from"] != "Lead" or related[0]["to"] != "Contact"
            or related[0]["foreignKey"] != "LeadId"):
        raise ValueError("CRM Lead CRUD refuses unknown delete relationship semantics")
    read_roles = _roles(ir, "CRM.LEADS.LIST", "List")
    result = {}
    for fid, (method, path, operation_id, grant, steps) in SPECS.items():
        feature = features[fid]
        api = feature.get("api") or {}
        if ((api.get("method"), api.get("path"), api.get("operationId")) != (method, path, operation_id)
                or feature.get("steps") != steps or feature.get("implementation") != "generated"
                or feature.get("kind") != ("query" if method == "GET" else "crud")
                or feature.get("entityId") != "Lead" or feature.get("scope") != "workspace"
                or feature.get("sideEffect") != ("read" if method == "GET" else "write")):
            raise ValueError(f"{fid}: contract does not match the reviewed CRM Lead CRUD slice")
        inputs = list(feature.get("input") or [])
        keys = ({"leadId": "uuid"} if method != "POST" else {}) | (
            LEAD_WRITE if method in ("POST", "PUT") else {})
        if (len(inputs) != len(keys) or {x["name"]: x["typeRef"] for x in inputs} != keys
                or any(not x["required"] or x.get("collection") for x in inputs)):
            raise ValueError(f"{fid}: request would expose unknown or reserved input fields")
        output = feature.get("output") or []
        if ((method == "DELETE" and output) or (method != "DELETE" and (
                len(output) != 1 or output[0].get("typeRef") != "Lead"
                or not output[0].get("required") or output[0].get("collection")))):
            raise ValueError(f"{fid}: invalid response contract")
        result[grant] = _roles(ir, fid, grant)
        if not result[grant] or not set(result[grant]) <= set(read_roles):
            raise ValueError(f"{fid}: explicit workspace grants and companion list access are required")
    for grant in ("Update", "Delete"):
        if not set(result[grant]) <= set(result["Read"]):
            raise ValueError(f"CRM Lead {grant} requires companion detail access for If-Match")
    sources = next((t for t in ir["types"] if t["name"] == "LeadSource" and t["kind"] == "constants"), None)
    if not sources or not sources["values"]:
        raise ValueError("CRM Lead CRUD requires the declared Source constants")
    result["sources"] = sources["values"]
    return result


def _roles(ir, fid, action):
    return sorted({matrix["roleId"] for matrix in ir["permissions"] for grant in matrix["grants"]
                   if grant["featureId"] == fid and grant["action"] == action and grant["scopeKind"] == "workspace"})


def emit(bindings):
    source = TEMPLATE.read_text(encoding="utf-8")
    for key in ("Read", "Create", "Update", "Delete", "sources"):
        marker = f"@@{key}@@"
        if source.count(marker) != 1:
            raise ValueError("Invalid reviewed template token: " + marker)
        values = [item.get("wireValue", item.get("name")) if isinstance(item, dict) else item
                  for item in bindings[key]]
        if not all(isinstance(item, str) and item for item in values):
            raise ValueError("Invalid projected literal: " + marker)
        source = source.replace(marker, ", ".join(literal(item) for item in values), 1)
    return source
