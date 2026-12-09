"""FE-02: OpenAPI 3.1 contract and typed fetch client generated from Business IR."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from runtime_generation import compile_queries, compile_details, emit_openapi_spec, emit_typescript_client
from .test_runtime_generation import fixture


def with_detail():
    ir=fixture()
    ir["features"].append({
        "id":"CRM.READ","name":"ReadLead","entityId":"Lead","kind":"query",
        "implementation":"generated","steps":["authorize","query"],
        "input":[{"name":"leadId","typeRef":"uuid","required":True,"collection":False}],
        "output":[{"typeRef":"Lead","required":True,"collection":False}],
        "api":{"method":"GET","path":"/api/leads/{leadId}","operationId":"crm_read"}
    })
    ir["permissions"][0]["grants"].append({
        "featureId":"CRM.READ","action":"Read","scopeKind":"workspace","scopeFieldId":None
    })
    return ir


class OpenApiTests(unittest.TestCase):
    def test_list_and_detail_operations_have_security_and_typed_responses(self):
        ir=with_detail()
        queries,_=compile_queries(ir)
        details,skipped=compile_details(ir,queries)
        self.assertEqual(len(details),1)
        self.assertEqual(skipped,[])
        spec=emit_openapi_spec(ir,queries,details)
        self.assertEqual(spec["openapi"],"3.1.0")
        self.assertEqual(spec["paths"]["/api/leads"]["get"]["operationId"],"crm_list")
        self.assertEqual(spec["paths"]["/api/leads/{leadId}"]["get"]["operationId"],"crm_read")
        self.assertIn("bearerAuth",spec["components"]["securitySchemes"])
        capability = spec["paths"]["/api/_businessforge/resource-capabilities"]["get"]
        self.assertEqual(capability["operationId"],"businessforge_resource_capabilities")
        self.assertEqual(capability["security"],[{"bearerAuth":[]}])
        self.assertIn("403",capability["responses"])
        self.assertIn("PageCrmLead",spec["components"]["schemas"])
        self.assertIn("CrmLead",spec["components"]["schemas"])

    def test_generated_client_uses_bearer_abort_and_problem_details(self):
        ir=with_detail()
        queries,_=compile_queries(ir)
        details,_=compile_details(ir,queries)
        source=emit_typescript_client(ir,queries,details)
        self.assertIn("createApiClient",source)
        self.assertIn("Authorization",source)
        self.assertIn("AbortSignal",source)
        self.assertIn("ApiError",source)
        self.assertIn("CrmLead",source)
        self.assertIn("Page<T>",source)

    def test_supported_custom_types_use_wire_values_in_openapi_and_typescript(self):
        ir=with_detail()
        ir["types"] = [
            {"name":"CustomerCode","kind":"recordStruct","baseType":"string","values":[]},
            {"name":"LeadSource","kind":"constants","baseType":None,"values":[
                {"id":"website","wireValue":"Website","label":"Website","codeName":"Website"},
                {"id":"referral","wireValue":"Referral","label":"Referral","codeName":"Referral"}]},
            {"name":"LeadStatus","kind":"enum","baseType":None,"values":[
                {"id":"new","wireValue":"New","label":"New","codeName":"New"},
                {"id":"qualified","wireValue":"Qualified","label":"Qualified","codeName":"Qualified"}]},
            {"name":"CustomerTier","kind":"class","baseType":"int","values":[]},
            {"name":"RegionId","kind":"lookup","baseType":"uuid","values":[]},
        ]
        ir["entities"][0]["fields"].extend([
            {"name":"CustomerCode","type":"CustomerCode","required":True},
            {"name":"Source","type":"LeadSource","required":False},
            {"name":"Status","type":"LeadStatus","required":True},
            {"name":"Tier","type":"CustomerTier","required":False},
            {"name":"RegionId","type":"RegionId","required":False},
        ])
        queries,_=compile_queries(ir)
        details,_=compile_details(ir,queries)
        spec=emit_openapi_spec(ir,queries,details)
        props=spec["components"]["schemas"]["CrmLead"]["properties"]
        self.assertEqual(props["customerCode"],{"type":"string"})
        self.assertEqual(props["source"],{"anyOf":[{"type":"string","enum":["Website","Referral"]},{"type":"null"}]})
        self.assertEqual(props["status"],{"type":"string","enum":["New","Qualified"]})
        self.assertEqual(props["tier"],{"anyOf":[{"type":"integer","format":"int32"},{"type":"null"}]})
        self.assertEqual(props["regionId"],{"anyOf":[{"type":"string","format":"uuid"},{"type":"null"}]})

        client=emit_typescript_client(ir,queries,details)
        self.assertIn("customerCode: string;",client)
        self.assertIn('source?: "Website" | "Referral" | null;',client)
        self.assertIn('status: "New" | "Qualified";',client)
        self.assertIn("tier?: number | null;",client)
        self.assertIn("regionId?: string | null;",client)

    def test_optional_fields_allow_null_in_openapi_and_typescript(self):
        ir=with_detail()
        ir["entities"][0]["fields"].append(
            {"name":"OptionalNote","type":"string","required":False}
        )
        spec=emit_openapi_spec(ir,[],[])
        schema=spec["components"]["schemas"]["CrmLead"]["properties"]["optionalNote"]
        self.assertEqual(schema,{"anyOf":[{"type":"string"},{"type":"null"}]})

        client=emit_typescript_client(ir,[],[])
        self.assertIn("optionalNote?: string | null;",client)

    def test_unsupported_or_duplicate_operation_ids_fail_closed(self):
        ir=with_detail()
        queries,_=compile_queries(ir)
        details,_=compile_details(ir,queries)
        duplicate=dict(details[0])
        duplicate["path"]="/api/leads/{other}"
        duplicate["operationId"]="crm_read"
        with self.assertRaisesRegex(ValueError,"(?i)duplicate"):
            emit_openapi_spec(ir,queries,details+[duplicate])


if __name__ == "__main__":
    unittest.main()
