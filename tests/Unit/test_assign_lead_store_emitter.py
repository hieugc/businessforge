"""The AssignLead transaction must never be inferred from an unrelated action or shape."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))

from assign_lead_store_emitter import append_assign_lead_store
from .test_backend_features import rich_ir


class AssignLeadStoreProjectionTests(unittest.TestCase):
    def setUp(self):
        self.ir = rich_ir()
        self.feature = self.ir["features"][-2]
        self.feature.update(
            id="CRM.LEADS.ASSIGN", scope="workspace", sideEffect="write",
            steps=["authorize", "validate", "call-feature:EnsureLeadAssignable",
                   "external-api:HRM", "save", "background:Notify"],
        )
        self.ir["entities"][0]["fields"].append({"name": "OwnerId", "type": "uuid", "required": False})
        self.ir["rules"][0].update(featureId=self.feature["id"], validatorTarget="fluentValidation",
                                   generatedFragment='RuleFor(x => x.Amount).GreaterThanOrEqualTo(0m).WithErrorCode("AMOUNT_MIN");')
        self.ef = {"workflowStores": [{"entity": "Lead", "key": "Id",
                                       "versionProperty": "BusinessForgeWorkflowVersion"}]}

    def test_only_emits_unregistered_transaction_when_bound(self):
        source = append_assign_lead_store("context\n", self.ir, self.ef)
        self.assertIn("class AssignLeadPostgresStore", source)
        self.assertNotIn("MapPost", source)
        self.assertNotIn("AddScoped", source)
        self.assertLess(source.index("ValidateAssignLead(row)"), source.index("continuation.AllowsAsync"))
        self.assertLess(source.index("StageNotificationAsync(dbTransaction"), source.index("transaction.CommitAsync"))

    def test_different_shapes_do_not_generate_write_adapter(self):
        for patch in ({"steps": self.feature["steps"][::-1]}, {"scope": "project"},
                      {"input": self.feature["input"] + [{"name": "amount", "typeRef": "decimal", "required": True}]}):
            with self.subTest(patch=patch):
                ir = {**self.ir, "features": [feature if feature is not self.feature else {**feature, **patch}
                                              for feature in self.ir["features"]]}
                self.assertEqual(append_assign_lead_store("context", ir, self.ef), "context")
        self.assertEqual(append_assign_lead_store("context", self.ir, {}), "context")
        self.ir["rules"][0].pop("generatedFragment")
        self.assertEqual(append_assign_lead_store("context", self.ir, self.ef), "context")
