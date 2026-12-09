"""Unregistered or ungranted custom actions must not enter the HTTP route plan."""
import copy
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from action_http_bindings import compile_action_routes, append_action_endpoints
from runtime_http import emit_program
from runtime_generation import compile_actions, emit_action_registration

IDENTITY = "CRM.LEADS.PROMOTE"


def fixture():
    return {
        "projectId": "crm", "types": [], "entities": [{"name": "Lead"}],
        "features": [{
            "id": IDENTITY, "name": "PromoteLead", "entityId": "Lead", "kind": "action",
            "implementation": "custom", "scope": "workspace", "sideEffect": "write",
            "steps": ["authorize", "save"], "input": [
                {"name": "leadId", "typeRef": "uuid", "required": True},
                {"name": "reason", "typeRef": "string", "required": True}],
            "output": [{"typeRef": "Lead", "required": True}],
            "api": {"method": "POST", "path": "/api/leads/{leadId}/promote", "operationId": "crm_lead_promote"},
        }],
        "permissions": [{"roleId": "Editor", "grants": [
            {"featureId": IDENTITY, "action": "Execute", "scopeKind": "workspace"}]}],
    }


class ActionHttpBindingsTests(unittest.TestCase):
    def test_opt_in_maps_exact_operation_route_and_separate_body(self):
        ir = fixture()
        actions, _ = compile_actions(ir)
        self.assertEqual([], compile_action_routes(ir, actions, []))
        binding, = compile_action_routes(ir, actions, [IDENTITY])
        self.assertEqual(binding["routePattern"], "/api/leads/{leadId:guid}/promote")
        self.assertEqual(binding["operationId"], "crm_lead_promote")
        self.assertEqual(binding["workspaceRoles"], ["Editor"])
        self.assertEqual(binding["readinessVerifier"], "DemandPromoteLeadHandler")
        self.assertEqual(binding["bodyFields"], [{"name": "Reason", "type": "string"}])

    def test_update_grant_cannot_activate_an_action(self):
        ir = fixture()
        ir["permissions"][0]["grants"][0]["action"] = "Update"
        actions, _ = compile_actions(ir)
        with self.assertRaisesRegex(ValueError, "Execute"):
            compile_action_routes(ir, actions, [IDENTITY])

    def test_unresolved_invariant_or_duplicate_operation_is_rejected(self):
        ir = fixture()
        actions, _ = compile_actions(ir)
        broken = copy.deepcopy(actions)
        broken[0]["unsupportedInvariantRuleIds"] = ["MISSING"]
        with self.assertRaisesRegex(ValueError, "invariant"):
            compile_action_routes(ir, broken, [IDENTITY])
        with self.assertRaisesRegex(ValueError, "unique"):
            compile_action_routes(ir, actions, [IDENTITY], [{"operationId": "CRM_LEAD_PROMOTE", "path": "/api/other"}])

    def test_route_collisions_ignore_the_name_of_the_template_parameter(self):
        ir = fixture()
        actions, _ = compile_actions(ir)
        occupied = [{"operationId": "other", "path": "/API/leads/{another:guid}/promote/"}]
        with self.assertRaisesRegex(ValueError, "unique"):
            compile_action_routes(ir, actions, [IDENTITY], occupied)

    def test_http_opt_in_rejects_body_shapes_outside_this_adapter(self):
        ir = fixture()
        ir["features"][0]["input"][1]["required"] = False
        actions, _ = compile_actions(ir)
        with self.assertRaisesRegex(ValueError, "body"):
            compile_action_routes(ir, actions, [IDENTITY])

    def test_registration_is_byte_identical_without_an_opt_in(self):
        actions, _ = compile_actions(fixture())
        registration = emit_action_registration(actions)
        self.assertEqual(append_action_endpoints(registration, []), registration)

    def test_program_wires_opted_in_actions_even_without_query_routes(self):
        source = emit_program("crm", False, True, action_startup=True)
        self.assertIn(".AddJwtBearer", source)
        self.assertIn("MapConfiguredBusinessActions(workspaceId)", source)
        self.assertNotIn("MapBusinessQueries", source)
        self.assertLess(source.index("RegisterDeveloperHandlers"), source.index("builder.Build()"))
        self.assertLess(source.index("MapConfiguredBusinessActions"), source.index("if (verifyActions)"))
        self.assertNotIn("MapConfiguredBusinessActions", emit_program("crm", True, True))


if __name__ == "__main__":
    unittest.main()
