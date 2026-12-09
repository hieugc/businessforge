"""Back the CRM mock handoff with basic contract consistency checks."""
import hashlib
import json
import unittest
from pathlib import Path
from uuid import UUID

ROOT = Path(__file__).resolve().parents[2]


class CrmLeadCrudContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = (ROOT / "business/projects/crm.json").read_bytes()
        cls.manifest = json.loads(cls.raw)
        cls.doc = json.loads((ROOT / "docs/contracts/crm-lead-crud.openapi.json").read_text())

    def test_status_digest_and_existing_list_operation(self):
        self.assertEqual(self.doc["x-businessforge-status"], "draft-not-implemented")
        self.assertEqual(self.doc["x-businessforge-manifest-sha256"], hashlib.sha256(self.raw).hexdigest())
        existing = next(x["api"]["operationId"] for x in self.manifest["features"] if x["id"] == "CRM.LEADS.LIST")
        self.assertEqual(self.doc["paths"]["/api/leads"]["get"]["operationId"], existing)

    def test_all_local_references_resolve_and_roles_do_not_infer_grants(self):
        stack = [self.doc]
        while stack:
            item = stack.pop()
            if isinstance(item, dict):
                if "$ref" in item:
                    self.assertTrue(item["$ref"].startswith("#/"))
                    target = self.doc
                    for key in item["$ref"][2:].split("/"):
                        target = target[key]
                    self.assertIsInstance(target, dict)
                stack.extend(item.values())
            elif isinstance(item, list):
                stack.extend(item)
        known = {role["id"] for role in self.manifest["roles"]}
        ops = [v for p in self.doc["paths"].values() for v in p.values()]
        self.assertEqual(len({op["operationId"] for op in ops}), 5)
        self.assertTrue(all(set(op["x-businessforge-draft-workspace-roles"]) <= known for op in ops))

    def test_contract_examples_and_destructive_write_guards(self):
        draft = self.doc["components"]["schemas"]
        write = self.doc["paths"]["/api/leads"]["post"]["requestBody"]["content"]["application/json"]["example"]
        self.assertEqual(set(write), {"name", "source", "amount"})
        self.assertEqual(set(write), set(draft["LeadWrite"]["required"]))
        self.assertIn(write["source"], draft["LeadWrite"]["properties"]["source"]["enum"])
        for field in ("id", "ownerId", "status"):
            self.assertNotIn(field, draft["LeadWrite"]["properties"])
            self.assertTrue(draft["Lead"]["properties"][field]["readOnly"])
        detail = self.doc["paths"]["/api/leads/{leadId}"]
        lead = detail["get"]["responses"]["200"]["content"]["application/json"]["example"]
        self.assertEqual(UUID(lead["id"]).version, 4)
        self.assertEqual(set(lead), set(draft["Lead"]["required"]))
        for method in ("put", "delete"):
            self.assertIn({"$ref": "#/components/parameters/IfMatch"}, detail[method]["parameters"])
            self.assertTrue({"412", "428"} <= set(detail[method]["responses"]))
        self.assertIn("409", detail["delete"]["responses"])
        self.assertNotIn("content", detail["delete"]["responses"]["204"])


if __name__ == "__main__":
    unittest.main()
