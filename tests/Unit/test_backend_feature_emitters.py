"""BE-03/04/05: contract tests for custom actions, scalar validation and workflows."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from runtime_generation import (
    compile_actions, emit_action_contracts, emit_action_registration,
    emit_validation_code, emit_workflow_code,
)


def base_ir():
    return {
        "projectId": "crm",
        "types": [],
        "entities": [{
            "name": "Lead", "stableId": "lead", "primaryKey": "Id",
            "fields": [
                {"name": "Id", "stableId": "lead-id", "type": "uuid", "required": True},
                {"name": "Name", "stableId": "lead-name", "type": "string", "required": True},
                {"name": "Score", "stableId": "lead-score", "type": "int", "required": True},
            ],
        }],
        "features": [{
            "id": "CRM.LEADS.ASSIGN", "name": "AssignLead", "kind": "action",
            "implementation": "custom", "entityId": "Lead",
            "input": [
                {"name": "leadId", "typeRef": "uuid", "required": True},
                {"name": "ownerId", "typeRef": "uuid", "required": True},
            ],
            "output": [{"typeRef": "Lead", "required": True}],
            "api": {"method": "POST", "path": "/api/leads/{leadId}/assign",
                    "operationId": "crm_leads_assign"},
            "steps": ["authorize", "validate", "save"],
        }],
        "rules": [
            {"id": "LEAD_NAME_REQUIRED", "entityName": "Lead", "fieldName": "Name",
             "fieldType": "string", "kind": "required", "errorCode": "NAME_REQUIRED",
             "message": "Name is required"},
            {"id": "LEAD_SCORE_MIN", "entityName": "Lead", "fieldName": "Score",
             "fieldType": "int", "kind": "minimum", "operand": 0,
             "errorCode": "SCORE_MIN", "message": "Score cannot be negative"},
            {"id": "LEAD_EMAIL_UNIQUE", "entityName": "Lead", "fieldName": "Email",
             "fieldType": "string", "kind": "unique", "validatorTarget": "databaseUnique"},
        ],
        "workflows": [{
            "id": "LEAD_LIFECYCLE", "name": "LeadLifecycle", "statusType": "LeadStatus",
            "entityId": "Lead", "stateField": "Status", "initialStateId": "NEW",
            "states": [{"id": "NEW"}, {"id": "QUALIFIED"}, {"id": "CONVERTED", "terminal": True}],
            "transitions": [
                {"id": "QUALIFY", "fromStateId": "NEW", "toStateId": "QUALIFIED",
                 "triggerId": "Qualify", "guardIds": []},
                {"id": "CONVERT", "fromStateId": "QUALIFIED", "toStateId": "CONVERTED",
                 "triggerId": "Convert", "guardIds": []},
            ],
        }],
    }


class CustomActionTests(unittest.TestCase):
    def test_action_contract_is_typed_and_registration_is_explicit(self):
        ir = base_ir()
        actions, skipped = compile_actions(ir)
        self.assertEqual(skipped, [])
        self.assertEqual(len(actions), 1)
        self.assertFalse(actions[0]["endpointEnabled"])
        contract = emit_action_contracts(ir, actions)
        registration = emit_action_registration(actions)
        self.assertIn("AssignLeadRequest(Guid LeadId, Guid OwnerId)", contract)
        self.assertIn("IAssignLeadHandler", contract)
        self.assertIn("BusinessActionContext", contract)
        self.assertIn("AddAssignLeadHandler<THandler>", registration)
        self.assertIn("Duplicate action handler", contract)

    def test_missing_or_ambiguous_output_fails_closed(self):
        ir = base_ir()
        ir["features"][0]["output"] = []
        actions, skipped = compile_actions(ir)
        self.assertEqual(actions, [])
        self.assertEqual(skipped[0]["reason"], "UNSUPPORTED_ACTION_CONTRACT")


class ValidationTests(unittest.TestCase):
    def test_supported_scalar_and_database_rules_are_classified(self):
        result = emit_validation_code(base_ir())
        self.assertEqual(result["implementedRuleIds"], ["LEAD_NAME_REQUIRED", "LEAD_SCORE_MIN"])
        self.assertEqual(result["databaseConstraintRuleIds"], ["LEAD_EMAIL_UNIQUE"])
        self.assertEqual(result["unresolvedRuleIds"], [])
        self.assertIn("string.IsNullOrWhiteSpace(entity.Name)", result["source"])
        self.assertIn("entity.Score < 0", result["source"])
        self.assertIn("SCORE_MIN", result["source"])

    def test_invalid_numeric_rule_is_rejected_not_silently_ignored(self):
        ir = base_ir()
        ir["rules"][1]["fieldType"] = "string"
        with self.assertRaisesRegex(ValueError, "non-numeric"):
            emit_validation_code(ir)


class WorkflowTests(unittest.TestCase):
    def test_unguarded_workflow_generates_typed_transitions(self):
        result = emit_workflow_code(base_ir())
        self.assertEqual(result["unsupported"], [])
        self.assertEqual(result["workflows"][0]["id"], "LEAD_LIFECYCLE")
        source = result["sources"][0]
        self.assertIn("TryFire", source)
        self.assertIn("StateMachine<", source)
        self.assertIn("UmlDotGraph.Format", source)
        self.assertIn("Qualify", source)
        self.assertIn("CONVERTED", source)
        self.assertIn("WORKFLOW_TRANSITION_INVALID", source)

    def test_guarded_workflow_is_not_emitted_as_unconditional_transition(self):
        ir = base_ir()
        ir["workflows"][0]["transitions"][0]["guardIds"] = ["CAN_QUALIFY"]
        result = emit_workflow_code(ir)
        self.assertIn("PermitIf", result["sources"][0])
        self.assertIn("WORKFLOW_GUARD_REQUIRED", result["sources"][0])
        self.assertEqual(result["unsupported"][0]["reason"], "WORKFLOW_GUARD_REGISTRY_NOT_WIRED")


if __name__ == "__main__":
    unittest.main()
