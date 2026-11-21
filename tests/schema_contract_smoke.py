"""B-01 manifest contract tests. Run after the .NET FullBuild target."""
import copy
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GENERATOR = ROOT / "tools" / "BusinessForge.ModelGen" / "BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business" / "schema" / "project-manifest-v1.schema.json"

VALID = {
    "schemaVersion": "1.0",
    "project": "sales",
    "types": [{"name": "Status", "kind": "enum", "values": ["Draft", "Paid"]}],
    "entities": [{"name": "Order", "fields": [
        {"name": "Id", "type": "uuid", "required": True},
        {"name": "Status", "type": "Status", "required": True}
    ]}],
    "features": [{"id": "SALES.ORDER.PAY", "name": "PayOrder",
                  "implementation": "custom", "steps": ["authorize", "save"]}]
}


class ManifestContracts(unittest.TestCase):
    def invoke(self, data, *, filename="sales.json", generate=False):
        with tempfile.TemporaryDirectory(prefix="bf-schema-contract-") as d:
            directory = Path(d)
            source = directory / "manifests"
            source.mkdir()
            (source / filename).write_text(json.dumps(data), encoding="utf-8")
            command = [
                "dotnet", "run", "--no-build", "--project", str(GENERATOR), "--",
                "--input", str(source), "--schema", str(SCHEMA)
            ]
            if generate:
                command += ["--csharp", str(directory / "output-cs"),
                            "--typescript", str(directory / "output-ts")]
            else:
                command += ["--validate-only", "true"]
            result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
            return result.returncode, result.stdout + result.stderr, (
                (directory / "output-cs").exists() or (directory / "output-ts").exists()
            )

    def test_valid_manifest(self):
        status, output, created = self.invoke(VALID)
        self.assertEqual(status, 0, output)
        self.assertIn("Validated 1 project manifest(s)", output)
        self.assertFalse(created)

    def test_empty_entities_are_valid_new_projects(self):
        data = copy.deepcopy(VALID)
        data["entities"] = []
        status, output, _ = self.invoke(data)
        self.assertEqual(status, 0, output)

    def test_required_entities_missing(self):
        data = copy.deepcopy(VALID)
        del data["entities"]
        status, output, _ = self.invoke(data)
        self.assertNotEqual(status, 0)
        self.assertIn("schema invalid", output)

    def test_required_field_must_be_boolean(self):
        data = copy.deepcopy(VALID)
        data["entities"][0]["fields"][0]["required"] = "yes"
        status, output, _ = self.invoke(data)
        self.assertNotEqual(status, 0)
        self.assertIn("schema invalid", output)

    def test_unknown_field_type_rejected(self):
        data = copy.deepcopy(VALID)
        data["entities"][0]["fields"][0]["type"] = "MissingType"
        status, output, _ = self.invoke(data)
        self.assertNotEqual(status, 0)
        self.assertIn("Unknown field type", output)

    def test_duplicate_fields_rejected(self):
        data = copy.deepcopy(VALID)
        data["entities"][0]["fields"].append(
            {"name": "Id", "type": "uuid", "required": True})
        status, output, _ = self.invoke(data)
        self.assertNotEqual(status, 0)
        self.assertIn("Duplicate field", output)

    def test_duplicate_feature_ids_rejected(self):
        data = copy.deepcopy(VALID)
        data["features"].append(copy.deepcopy(data["features"][0]))
        status, output, _ = self.invoke(data)
        self.assertNotEqual(status, 0)
        self.assertIn("Duplicate feature id", output)

    def test_project_must_match_manifest_filename(self):
        status, output, _ = self.invoke(VALID, filename="different.json")
        self.assertNotEqual(status, 0)
        self.assertIn("project does not match filename", output)

    def test_generator_does_not_write_outputs_for_invalid_input(self):
        data = copy.deepcopy(VALID)
        data["entities"][0]["fields"][0]["type"] = "UndefinedType"
        status, output, created = self.invoke(data, generate=True)
        self.assertNotEqual(status, 0)
        self.assertIn("Unknown field type", output)
        self.assertFalse(created)



    def test_feature_input_type_ref_must_resolve_before_generation(self):
        data = copy.deepcopy(VALID)
        data["features"][0]["input"] = [
            {"id": "order-id", "name": "orderId", "typeRef": "MissingType", "required": True}
        ]
        status, output, created = self.invoke(data, generate=True)
        self.assertNotEqual(status, 0)
        self.assertIn("Unknown feature input type", output)
        self.assertFalse(created)

    def test_feature_output_type_ref_must_resolve(self):
        data = copy.deepcopy(VALID)
        data["features"][0]["output"] = {
            "id": "order-result", "name": "Order", "typeRef": "MissingType", "required": True
        }
        status, output, created = self.invoke(data, generate=True)
        self.assertNotEqual(status, 0)
        self.assertIn("Unknown feature output type", output)
        self.assertFalse(created)

    def test_feature_operation_ids_must_be_unique(self):
        data = copy.deepcopy(VALID)
        data["features"][0]["api"] = {"method": "GET", "path": "/orders", "operationId": "orders_list"}
        second = copy.deepcopy(data["features"][0])
        second.update({"id": "SALES.ORDER.CREATE", "name": "CreateOrder"})
        second["api"] = {"method": "POST", "path": "/orders", "operationId": "orders_list"}
        data["features"].append(second)
        status, output, _ = self.invoke(data)
        self.assertNotEqual(status, 0)
        self.assertIn("Duplicate feature operationId", output)


    def test_crm_assign_lead_has_typed_input_and_lead_output(self):
        crm = json.loads((ROOT / "business" / "projects" / "crm.json").read_text(encoding="utf-8"))
        assign = next(feature for feature in crm["features"] if feature["id"] == "CRM.LEADS.ASSIGN")
        self.assertEqual([(item["name"], item["typeRef"], item["required"]) for item in assign["input"]],
                         [("leadId", "uuid", True), ("ownerId", "uuid", True)])
        self.assertEqual(assign["output"]["typeRef"], "Lead")
        self.assertEqual(assign["api"]["method"], "POST")
        self.assertEqual(assign["api"]["operationId"], "crm_leads_assign")

    def test_crm_get_list_and_post_assign_have_distinct_operation_ids(self):
        crm = json.loads((ROOT / "business" / "projects" / "crm.json").read_text(encoding="utf-8"))
        operations = {feature["api"]["method"]: feature["api"]["operationId"] for feature in crm["features"] if "api" in feature}
        self.assertIn("GET", operations)
        self.assertIn("POST", operations)
        self.assertNotEqual(operations["GET"], operations["POST"])


    def test_missing_feature_input_type_ref_fails_before_output(self):
        data = copy.deepcopy(VALID)
        data["features"][0]["input"] = [
            {"id": "order-id", "name": "orderId", "required": True}
        ]
        status, output, created = self.invoke(data, generate=True)
        self.assertNotEqual(status, 0)
        self.assertIn("Missing or invalid typeRef", output)
        self.assertFalse(created)

if __name__ == "__main__":
    unittest.main()
