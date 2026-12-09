"""D-04/AR-04/BE-07: deterministic fixtures and generated file ownership."""
import json
import sys
import tempfile
import unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2] / "scripts"))
from generation_artifacts import reference_seeds, inventory, verify_inventory, check_layout, is_custom_source

class ArtifactTests(unittest.TestCase):
    def test_seed_catalog_uses_lookup_keys_only(self):
        ir={"types":[{"kind":"lookup","id":"status","name":"Status","lookupEntityId":"StatusRow","keyField":"Id","labelField":"Name","baseType":"int","values":[{"id":"two","wireValue":"2","label":"Two"},{"id":"one","wireValue":"1","label":"One"}]},
                     {"kind":"enum","name":"Ignored","values":[]}],
            "entities":[{"name":"StatusRow","stableId":"status-row","primaryKey":"Id","fields":[{"name":"Id","type":"int","required":True},{"name":"Name","type":"string","required":True}]}],
            "relationships":[]}
        result=reference_seeds(ir)
        self.assertEqual(result["rows"],[{"entityId":"status-row","key":1,"fields":{"Id":1,"Name":"One"}},{"entityId":"status-row","key":2,"fields":{"Id":2,"Name":"Two"}}])
        self.assertFalse(result["applied"])
        self.assertEqual(result["unsupported"],[])

    def test_seed_fails_closed_on_missing_required_field(self):
        ir={"types":[{"kind":"lookup","id":"status","lookupEntityId":"Row","keyField":"Id","labelField":"Name","baseType":"string","values":[{"wireValue":"a","label":"A"}]}],
            "entities":[{"name":"Row","stableId":"Row","primaryKey":"Id","fields":[{"name":"Id","required":True},{"name":"Name","required":True},{"name":"Tenant","required":True}]}],
            "relationships":[]}
        result=reference_seeds(ir)
        self.assertEqual(result["rows"],[])
        self.assertEqual(len(result["unsupported"]),1)

    def test_custom_frontend_extensions_are_preserved_but_generated_outputs_are_not_owned(self):
        self.assertTrue(is_custom_source("frontend/src/Custom/LeadBadge.tsx"))
        self.assertTrue(is_custom_source("frontend/src/Custom/lead-format.ts"))
        self.assertTrue(is_custom_source("frontend/src/Custom/theme.css"))
        self.assertTrue(is_custom_source("src/App.Web/Custom/LeadRoutes.cs"))
        self.assertFalse(is_custom_source("frontend/src/generated/LeadBadge.tsx"))
        self.assertFalse(is_custom_source("frontend/src/Custom/LeadBadge.generated.ts"))
        self.assertFalse(is_custom_source("frontend/src/Custom/LeadBadge.d.ts"))
        self.assertFalse(is_custom_source("frontend/src/Custom/../generated/queries.ts"))
        self.assertFalse(is_custom_source("frontend/src/Custom/.env"))

    def test_inventory_detects_modified_missing_and_added_files(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            (root/"a.cs").write_text("original")
            record=inventory(root)
            self.assertEqual(verify_inventory(root,record),[])
            (root/"a.cs").write_text("edited")
            (root/"new.cs").write_text("new")
            self.assertEqual(set(verify_inventory(root,record)),{"modified:a.cs","added:new.cs"})
            (root/"a.cs").unlink()
            self.assertIn("missing:a.cs",verify_inventory(root,record))

    def test_inventory_rejects_symlinks(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            (root/"link").symlink_to("/tmp")
            with self.assertRaises(ValueError):
                inventory(root)

    def test_layout_rejects_forbidden_layer_imports_and_ef_packages(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            projects={}
            for name in ("Domain","Application","Infrastructure","Web"):
                folder=root/"src"/("App."+name)
                folder.mkdir(parents=True)
                project=folder/("App."+name+".csproj")
                project.write_text("<Project/>")
                projects[name]=project
            projects["Domain"].write_text(
                '<Project><ItemGroup><PackageReference Include="Microsoft.EntityFrameworkCore" Version="10.0.0"/></ItemGroup></Project>'
            )
            (projects["Domain"].parent/"Bad.cs").write_text(
                "using Microsoft.EntityFrameworkCore;\nnamespace App.Domain;\n"
            )
            result=check_layout(root,projects,[])
            self.assertEqual(result["status"],"Failed")
            self.assertIn("forbidden-package:Domain:Microsoft.EntityFrameworkCore",result["diagnostics"])
            self.assertTrue(any(item.startswith("forbidden-using:Domain:") and item.endswith("Bad.cs:1:Microsoft.EntityFrameworkCore") for item in result["diagnostics"]))

    def test_layout_rejects_direct_dbcontext_construction_in_generated_endpoints(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            projects={}
            for name in ("Domain","Application","Infrastructure","Web"):
                folder=root/"src"/("App."+name)
                folder.mkdir(parents=True)
                project=folder/("App."+name+".csproj")
                project.write_text("<Project/>")
                projects[name]=project
            endpoint=projects["Web"].parent/"BusinessQueryEndpoints.g.cs"
            endpoint.write_text(
                "namespace App.Web;\npublic static class Routes { public static object Build() => new CrmDbContext(); }\n"
            )
            result=check_layout(root,projects,[])
            self.assertEqual(result["status"],"Failed")
            self.assertTrue(any(item.startswith("endpoint-constructs-dbcontext:BusinessQueryEndpoints.g.cs:2") for item in result["diagnostics"]))

    def test_layout_rejects_project_reference_cycles(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            projects={}
            for name in ("Domain","Application","Infrastructure","Web"):
                folder=root/"src"/("App."+name)
                folder.mkdir(parents=True)
                project=folder/("App."+name+".csproj")
                project.write_text("<Project/>")
                projects[name]=project
            projects["Domain"].write_text('<Project><ItemGroup><ProjectReference Include="../App.Web/App.Web.csproj"/></ItemGroup></Project>')
            projects["Web"].write_text('<Project><ItemGroup><ProjectReference Include="../App.Domain/App.Domain.csproj"/></ItemGroup></Project>')
            result=check_layout(root,projects,[])
            self.assertEqual(result["status"],"Failed")
            self.assertIn("project-reference-cycle",result["diagnostics"])

    def test_layout_rejects_extra_project_reference(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            projects={}
            for name in ("Domain","Application","Infrastructure","Web"):
                p=root/name/(name+".csproj")
                p.parent.mkdir()
                p.write_text("<Project/>")
                projects[name]=p
            projects["Domain"].write_text('<Project><ItemGroup><ProjectReference Include="../Web/Web.csproj"/></ItemGroup></Project>')
            result=check_layout(root,projects,[{"fromProject":"Application","toProject":"Domain"}])
            self.assertEqual(result["status"],"Failed")
            self.assertIn("unexpected-reference:Domain:Web",result["diagnostics"])

    def test_layout_checks_references_from_release_imports(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            projects = {}
            for name in ("Domain", "Infrastructure"):
                project = root / f"App.{name}" / f"App.{name}.csproj"
                project.parent.mkdir()
                project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                                   '<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
                projects[name] = project
            (projects["Infrastructure"].parent / "OtherLayer.cs").write_text("namespace App.Infrastructure;")

            self.assertEqual(check_layout(root, projects, [])["status"], "Passed")
            (root / "Directory.Build.targets").write_text("""
                <Project>
                  <ItemGroup Condition="'$(Configuration)' == 'Release' And '$(MSBuildProjectName)' == 'App.Domain'">
                    <ProjectReference Include="../App.Infrastructure/App.Infrastructure.csproj" />
                    <PackageReference Include="Microsoft.EntityFrameworkCore" Version="10.0.3" />
                    <Compile Include="../App.Infrastructure/OtherLayer.cs" Link="Borrowed.cs" />
                  </ItemGroup>
                </Project>
                """)
            result = check_layout(root, projects, [])
            self.assertEqual(result["status"], "Failed")
            self.assertIn("unexpected-reference:Domain:Infrastructure", result["diagnostics"])
            self.assertIn("forbidden-package:Domain:Microsoft.EntityFrameworkCore", result["diagnostics"])
            self.assertIn("compile-source-outside-project:Domain", result["diagnostics"])
