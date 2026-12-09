"""BE-03/04/05: generated action contracts, business validation and workflows."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from runtime_generation import compile_actions, emit_action_contracts, emit_action_registration, emit_validation_code, emit_workflow_code
from .test_runtime_generation import fixture


def rich_ir():
    ir = fixture()
    ir["types"] = [{"name":"LeadStatus","kind":"enum","values":["New","Qualified","Converted"]}]
    ir["entities"][0]["fields"].extend([
        {"name":"Status","stableId":"Lead.Status","type":"LeadStatus","required":True},
        {"name":"Amount","stableId":"lead-amount","type":"decimal","required":True}
    ])
    ir["features"].extend([
        {"id":"CRM.ASSIGN","name":"AssignLead","entityId":"Lead","kind":"action","implementation":"custom",
         "input":[{"name":"leadId","typeRef":"uuid","required":True},
                  {"name":"ownerId","typeRef":"uuid","required":True}],
         "output":[{"typeRef":"Lead","required":True,"collection":False}],
         "api":{"method":"POST","path":"/api/leads/{leadId}/assign","operationId":"crm_assign"},
         "steps":["authorize","validate","save"]},
        {"id":"CRM.QUALIFY","name":"Qualify","entityId":"Lead","kind":"action","implementation":"custom",
         "input":[{"name":"leadId","typeRef":"uuid","required":True}],
         "output":[{"typeRef":"Lead","collection":False}],
         "steps":["authorize","validate","save"]}
    ])
    ir["rules"] = [
        {"id":"LEAD_AMOUNT_MIN","entityId":"Lead","fieldName":"Amount","fieldType":"decimal",
         "kind":"minimum","operand":0,"errorCode":"AMOUNT_MIN","message":"Amount must be zero or greater"},
        {"id":"CONTACT_EMAIL_DOMAIN","entityId":"Lead","fieldName":"Name","fieldType":"string",
         "kind":"customAsync","errorCode":"NAME_POLICY","message":"Name policy failed"}
    ]
    ir["workflows"] = [{
        "id":"CRM.LEAD.LIFECYCLE","name":"LeadLifecycle","entityId":"Lead","statusType":"LeadStatus",
        "stateField":"Status","initialStateId":"New",
        "states":[{"id":"New","terminal":False},{"id":"Qualified","terminal":False},
                 {"id":"Converted","terminal":True,"terminalErrorCode":"LEAD_TERMINAL"}],
        "transitions":[{"id":"QUALIFY","fromStateId":"New","toStateId":"Qualified",
                        "triggerId":"CRM.QUALIFY","guardIds":[]}]
    }]
    return ir


class ActionContractTests(unittest.TestCase):
    def test_custom_actions_emit_typed_contracts_but_no_unimplemented_route(self):
        ir = rich_ir()
        actions, skipped = compile_actions(ir)
        self.assertEqual([a["featureId"] for a in actions], ["CRM.ASSIGN", "CRM.QUALIFY"])
        self.assertEqual(skipped, [])
        source = emit_action_contracts(ir, actions)
        self.assertIn("AssignLeadRequest", source)
        self.assertIn("Guid LeadId", source)
        self.assertIn("Guid OwnerId", source)
        self.assertIn("IBusinessActionHandler<AssignLeadRequest, CrmLead>", source)
        self.assertIn("IBusinessActionHandlerRegistry", source)
        registration = emit_action_registration(actions)
        self.assertIn("AddAssignLeadHandler<THandler>", registration)
        self.assertIn("AddScoped<IBusinessActionHandlerDescriptor, THandler>()", registration)
        self.assertNotIn("AddScoped<IAssignLeadHandler", registration)
        self.assertIn("IBusinessActionHandler", source)
        self.assertNotIn("MapPost", source)

    def test_action_contract_rejects_duplicate_names_and_unknown_types(self):
        ir = rich_ir()
        ir["features"][-1]["name"] = "AssignLead"
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            compile_actions(ir)
        ir = rich_ir()
        ir["features"][-1]["input"][0]["typeRef"] = "UntrustedType"
        actions, skipped = compile_actions(ir)
        self.assertEqual(len(actions), 1)
        self.assertEqual(skipped[0]["reason"], "UNSUPPORTED_ACTION_CONTRACT")


class ValidationEmitterTests(unittest.TestCase):
    def test_numeric_rule_is_executable_and_custom_rule_is_reported_unresolved(self):
        emitted = emit_validation_code(rich_ir())
        self.assertIn("entity.Amount < 0m", emitted["source"])
        self.assertIn("AMOUNT_MIN", emitted["source"])
        self.assertEqual(emitted["implementedRuleIds"], ["LEAD_AMOUNT_MIN"])
        self.assertEqual(emitted["unresolvedRuleIds"], ["CONTACT_EMAIL_DOMAIN"])

    def test_feature_bound_scalar_never_appears_in_global_validator(self):
        ir = rich_ir()
        ir["rules"][0].update(featureId="CRM.ASSIGN", validatorTarget="fluentValidation",
                              generatedFragment='RuleFor(x => x.Amount).GreaterThanOrEqualTo(0m).WithErrorCode("AMOUNT_MIN");')
        emitted = emit_validation_code(ir)
        entity, action = emitted["source"].split("public static class StoredBusinessActionValidation")
        self.assertNotIn("AMOUNT_MIN", entity)
        self.assertIn("ValidateAssignLead(CrmLead entity)", action)
        self.assertIn("LEAD_AMOUNT_MIN", action)
        self.assertNotIn("ValidateQualify", action)
        self.assertNotIn("LEAD_AMOUNT_MIN", emitted["implementedRuleIds"])
        self.assertIn("LEAD_AMOUNT_MIN", emitted["unresolvedRuleIds"])
        self.assertEqual(emitted["storedActionValidators"][0]["featureId"], "CRM.ASSIGN")

    def test_invalid_rule_member_is_rejected_not_interpolated(self):
        ir = rich_ir()
        ir["rules"][0]["fieldName"] = "Amount;System.IO.File"
        with self.assertRaises(ValueError):
            emit_validation_code(ir)


class WorkflowEmitterTests(unittest.TestCase):
    def test_workflow_emits_typed_transition_and_terminal_error(self):
        emitted = emit_workflow_code(rich_ir())
        self.assertEqual(len(emitted["workflows"]), 1)
        source = emitted["sources"][0]
        self.assertIn("CrmLeadStatus.New", source)
        self.assertIn("CrmLeadStatus.Qualified", source)
        self.assertIn("LEAD_TERMINAL", source)
        self.assertIn("WORKFLOW_TRANSITION_INVALID", source)

    def test_guarded_workflow_fails_closed_until_guard_registry_exists(self):
        ir = rich_ir()
        ir["workflows"][0]["transitions"][0]["guardIds"] = ["CRM.CHECK"]
        emitted = emit_workflow_code(ir)
        source, = emitted["sources"]
        self.assertIn("WORKFLOW_GUARD_REQUIRED", source)
        self.assertIn("WORKFLOW_GUARD_NOT_REGISTERED", source)
        self.assertIn("approvedTransition == ", source)
        self.assertEqual(emitted["unsupported"][0]["reason"], "WORKFLOW_GUARD_REGISTRY_NOT_WIRED")


if __name__ == "__main__":
    unittest.main()
