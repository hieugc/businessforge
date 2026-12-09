"""B-02 entity, field, datatype and relationship contracts."""
import copy
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GENERATOR = ROOT / "src" / "BusinessForge.ModelGen" / "BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business" / "schema" / "project-manifest-v1.schema.json"

BASE = {
    "schemaVersion": "1.0",
    "project": "sales",
    "types": [],
    "entities": [
        {"name": "Customer", "primaryKey": "Id", "fields": [
            {"name": "Id", "type": "uuid", "required": True}
        ]},
        {"name": "Order", "fields": [
            {"name": "Id", "type": "uuid", "required": True},
            {"name": "CustomerId", "type": "uuid", "required": True}
        ]}
    ],
    "relationships": [{
        "name": "Orders", "from": "Customer", "to": "Order",
        "cardinality": "oneToMany", "foreignKey": "CustomerId",
        "inverseName": "Customer", "onDelete": "restrict"
    }]
}


class EntityRelationshipContracts(unittest.TestCase):
    def invoke(self, data, generate=False):
        with tempfile.TemporaryDirectory(prefix="bf-b02-contract-") as d:
            directory = Path(d)
            source = directory / "manifests"
            source.mkdir()
            (source / "sales.json").write_text(json.dumps(data), encoding="utf-8")
            command = [
                "dotnet", "run", "--configuration", "Release", "--no-build", "--project", str(GENERATOR), "--",
                "--input", str(source), "--schema", str(SCHEMA)
            ]
            if generate:
                cs_dir, ts_dir = directory / "cs", directory / "ts"
                command += ["--csharp", str(cs_dir), "--typescript", str(ts_dir)]
            else:
                command += ["--validate-only", "true"]
            result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
            cs = (cs_dir / "Sales.g.cs").read_text() if generate and (cs_dir / "Sales.g.cs").exists() else ""
            ts = (ts_dir / "sales.generated.ts").read_text() if generate and (ts_dir / "sales.generated.ts").exists() else ""
            return result.returncode, result.stdout + result.stderr, cs, ts

    def test_one_to_many_generates_both_navigation_sides(self):
        code, output, cs, ts = self.invoke(copy.deepcopy(BASE), generate=True)
        self.assertEqual(code, 0, output)
        self.assertIn("ICollection<SalesOrder> Orders", cs)
        self.assertIn("SalesCustomer Customer", cs)
        self.assertIn("Orders: SalesOrder[]", ts)
        self.assertIn("Customer: SalesCustomer", ts)

    def test_optional_foreign_key_generates_nullable_inverse(self):
        data = copy.deepcopy(BASE)
        data["entities"][1]["fields"][1]["required"] = False
        data["relationships"][0]["onDelete"] = "setNull"
        code, output, cs, ts = self.invoke(data, generate=True)
        self.assertEqual(code, 0, output)
        self.assertIn("SalesCustomer? Customer", cs)
        self.assertIn("Customer?: SalesCustomer | null", ts)

    def test_many_to_one_generates_singular_and_collection_navigation(self):
        data = copy.deepcopy(BASE)
        data["relationships"] = [{
            "name": "Customer", "from": "Order", "to": "Customer",
            "cardinality": "manyToOne", "foreignKey": "CustomerId",
            "inverseName": "Orders"
        }]
        code, output, cs, ts = self.invoke(data, generate=True)
        self.assertEqual(code, 0, output)
        self.assertIn("SalesCustomer Customer", cs)
        self.assertIn("ICollection<SalesOrder> Orders", cs)
        self.assertIn("Customer: SalesCustomer", ts)
        self.assertIn("Orders: SalesOrder[]", ts)

    def test_many_to_many_generates_collections_on_both_entities(self):
        data = copy.deepcopy(BASE)
        data["entities"][0]["fields"].append({"name": "RegionCode", "type": "string", "required": True})
        data["entities"][1]["fields"].append({"name": "TagCode", "type": "string", "required": True})
        data["relationships"] = [{
            "name": "Orders", "from": "Customer", "to": "Order",
            "cardinality": "manyToMany", "inverseName": "Customers",
            "joinTable": "customer_orders"
        }]
        code, output, cs, ts = self.invoke(data, generate=True)
        self.assertEqual(code, 0, output)
        self.assertIn("ICollection<SalesOrder> Orders", cs)
        self.assertIn("ICollection<SalesCustomer> Customers", cs)
        self.assertIn("Orders: SalesOrder[]", ts)
        self.assertIn("Customers: SalesCustomer[]", ts)

    def test_unknown_relationship_target_is_rejected(self):
        data = copy.deepcopy(BASE)
        data["relationships"][0]["to"] = "MissingEntity"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Unknown relationship target", output)

    def test_missing_foreign_key_is_rejected(self):
        data = copy.deepcopy(BASE)
        data["relationships"][0]["foreignKey"] = "MissingId"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Unknown foreign key", output)

    def test_foreign_key_type_must_match_primary_key(self):
        data = copy.deepcopy(BASE)
        data["entities"][1]["fields"][1]["type"] = "string"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("does not match primary key type", output)

    def test_one_to_one_requires_unique_foreign_key(self):
        data = copy.deepcopy(BASE)
        data["relationships"][0]["cardinality"] = "oneToOne"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("must be unique", output)

    def test_one_to_one_with_unique_foreign_key_generates_singular_navigation(self):
        data = copy.deepcopy(BASE)
        data["entities"][1]["fields"][1]["unique"] = True
        data["relationships"][0]["cardinality"] = "oneToOne"
        code, output, cs, ts = self.invoke(data, generate=True)
        self.assertEqual(code, 0, output)
        self.assertIn("SalesOrder? Orders", cs)
        self.assertIn("SalesCustomer Customer", cs)
        self.assertIn("Orders?: SalesOrder | null", ts)
        self.assertIn("Customer: SalesCustomer", ts)

    def test_set_null_requires_optional_foreign_key(self):
        data = copy.deepcopy(BASE)
        data["relationships"][0]["onDelete"] = "setNull"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("SET NULL requires an optional foreign key", output)

    def test_many_to_many_requires_join_table(self):
        data = copy.deepcopy(BASE)
        data["relationships"][0] = {
            "name": "Orders", "from": "Customer", "to": "Order",
            "cardinality": "manyToMany", "inverseName": "Customers"
        }
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertTrue("schema invalid" in output or "joinTable is required" in output, output)

    def test_unknown_cardinality_is_rejected_by_manifest_schema(self):
        data = copy.deepcopy(BASE)
        data["relationships"][0]["cardinality"] = "oneToManyToMany"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("schema invalid", output)

    def test_unknown_delete_policy_is_rejected_by_manifest_schema(self):
        data = copy.deepcopy(BASE)
        data["relationships"][0]["onDelete"] = "softDelete"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("schema invalid", output)

    def test_many_to_many_rejects_foreign_key_delete_policy(self):
        data = copy.deepcopy(BASE)
        data["relationships"] = [{
            "name": "Orders", "from": "Customer", "to": "Order",
            "cardinality": "manyToMany", "joinTable": "CustomerOrders",
            "inverseName": "Customers", "onDelete": "cascade"
        }]
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("onDelete is configured on foreign-key relationships", output)

    def test_duplicate_join_table_names_are_rejected_case_insensitively(self):
        data = copy.deepcopy(BASE)
        data["relationships"] = [
            {"name": "Orders", "from": "Customer", "to": "Order",
             "cardinality": "manyToMany", "joinTable": "CustomerOrders"},
            {"name": "OrdersAgain", "from": "Customer", "to": "Order",
             "cardinality": "manyToMany", "joinTable": "customerorders"}
        ]
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Duplicate joinTable", output)

    def test_unique_foreign_key_is_rejected_for_one_to_many(self):
        data = copy.deepcopy(BASE)
        data["entities"][1]["fields"][1]["unique"] = True
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("unique foreign key is only valid for oneToOne", output)

    def test_navigation_name_cannot_collide_with_scalar_field(self):
        data = copy.deepcopy(BASE)
        data["entities"][0]["fields"].append(
            {"name": "Orders", "type": "string", "required": False})
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Navigation name collides", output)

    def test_primary_key_must_exist_and_be_required(self):
        data = copy.deepcopy(BASE)
        data["entities"][0]["primaryKey"] = "MissingId"
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Primary key field not found", output)

        data = copy.deepcopy(BASE)
        data["entities"][0]["fields"][0]["required"] = False
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Primary key must be required", output)

    def test_decimal_precision_and_scale_are_validated(self):
        data = copy.deepcopy(BASE)
        data["entities"][1]["fields"].append({
            "name": "Total", "type": "decimal", "required": True,
            "precision": 18, "scale": 2
        })
        code, output, _, _ = self.invoke(data)
        self.assertEqual(code, 0, output)

        data["entities"][1]["fields"][-1]["scale"] = 19
        code, output, _, _ = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("scale cannot exceed precision", output)

    def test_extended_primitives_are_generated(self):
        data = copy.deepcopy(BASE)
        data["entities"][0]["fields"].extend([
            {"name": "Offset", "type": "short", "required": True},
            {"name": "Ratio", "type": "double", "required": True},
            {"name": "StartedAt", "type": "time", "required": True},
            {"name": "Payload", "type": "binary", "required": False}
        ])
        code, output, cs, ts = self.invoke(data, generate=True)
        self.assertEqual(code, 0, output)
        self.assertIn("short Offset", cs)
        self.assertIn("double Ratio", cs)
        self.assertIn("System.TimeOnly StartedAt", cs)
        self.assertIn("byte[]? Payload", cs)
        self.assertIn("Offset: number", ts)
        self.assertIn("Ratio: number", ts)
        self.assertIn("StartedAt: string", ts)
        self.assertIn("Payload?: Uint8Array | null", ts)


if __name__ == "__main__":
    unittest.main()
