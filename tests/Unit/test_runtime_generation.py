"""BE-02/BE-06: test actual generated query contract and deny-by-default behavior."""
import sys
import unittest
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from runtime_generation import compile_queries, emit_query_endpoints

def fixture():
    return {
        "projectId": "crm",
        "entities": [{"name":"Lead","stableId":"Lead","primaryKey":"Id","fields":[
            {"name":"Id","stableId":"Lead.Id","type":"uuid","required":True},
            {"name":"OwnerId","stableId":"lead-owner","type":"uuid","required":False},
            {"name":"Name","stableId":"Lead.Name","type":"string","required":True}]}],
        "features":[{"id":"CRM.LIST","name":"ListLeads","entityId":"Lead","kind":"query",
            "implementation":"generated","input":[],"output":[{"typeRef":"Lead","collection":True}],
            "api":{"method":"GET","path":"/api/leads","operationId":"crm_list"},
            "steps":["authorize","query"]}],
        "permissions":[{"roleId":"Viewer","grants":[{"featureId":"CRM.LIST","action":"List","scopeKind":"workspace","scopeFieldId":None}]}]
    }

class RuntimeGenerationTests(unittest.TestCase):
    def test_only_explicit_granted_query_is_generated(self):
        ir = fixture()
        queries, skipped = compile_queries(ir)
        self.assertEqual(len(queries), 1)
        self.assertEqual(queries[0]["operationId"], "crm_list")
        self.assertEqual(queries[0]["workspaceRoles"], ["Viewer"])
        self.assertEqual(skipped, [])
        source = emit_query_endpoints(ir, queries)
        self.assertIn('RequireAuthorization()', source)
        self.assertIn('workspace_id', source)
        self.assertIn('OrderBy', source)
        self.assertIn('AsNoTracking()', source)
        self.assertNotIn('SaveChanges', source)

    def test_no_grants_no_route(self):
        ir = fixture()
        ir["permissions"] = []
        queries, skipped = compile_queries(ir)
        self.assertEqual(queries, [])
        self.assertEqual(skipped[0]["reason"], "NO_SUPPORTED_GRANT")

    def test_owner_filter_is_not_replaced_by_workspace_access(self):
        ir = fixture()
        grant = ir["permissions"][0]["grants"][0]
        grant.update(scopeKind="owner", scopeFieldId="lead-owner")
        queries, _ = compile_queries(ir)
        self.assertEqual(queries[0]["workspaceRoles"], [])
        self.assertEqual(queries[0]["ownerRoles"], [{"role":"Viewer","field":"OwnerId"}])
        source = emit_query_endpoints(ir, queries)
        self.assertIn('e.OwnerId == actorId', source)
        self.assertIn('FindFirst("sub")', source)
        self.assertIn('validActor && (user.IsInRole("Viewer"))', source)

    def test_resource_capability_route_is_reserved_and_absent_when_no_queries(self):
        ir = fixture()
        self.assertNotIn('resource-capabilities',emit_query_endpoints(ir,[]))
        ir["features"][0]["api"]["path"] = "/api/_BusinessForge/resource-capabilities"
        queries,_ = compile_queries(ir)
        with self.assertRaisesRegex(ValueError,"reserved resource capabilities"):
            emit_query_endpoints(ir,queries)

    def test_custom_and_undeclared_steps_are_not_executed(self):
        ir = fixture()
        ir["features"][0]["steps"].append("external-api:HRM")
        self.assertEqual(compile_queries(ir)[0], [])
        ir["features"][0]["steps"] = ["authorize","query"]
        ir["features"][0]["implementation"] = "custom"
        self.assertEqual(compile_queries(ir)[0], [])

    def test_routes_must_be_static_safe_and_unique(self):
        import copy
        ir = fixture()
        ir["features"][0]["api"]["path"] = '/api/{id}'
        self.assertEqual(compile_queries(ir)[0], [])
        ir = fixture()
        duplicate = copy.deepcopy(ir["features"][0])
        duplicate["id"] = "CRM.OTHER"
        duplicate["api"]["operationId"] = "crm_other"
        ir["features"].append(duplicate)
        ir["permissions"][0]["grants"].append({"featureId":"CRM.OTHER","action":"List","scopeKind":"workspace"})
        with self.assertRaises(ValueError):
            compile_queries(ir)

if __name__ == "__main__":
    unittest.main()
