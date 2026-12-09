"""Guard the initial feature-first skeleton and dependency direction."""
import json
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
RULES = json.loads((ROOT / "architecture/rules/scaffold.json").read_text(encoding="utf-8"))


class ScaffoldArchitectureTests(unittest.TestCase):
    def test_feature_directories_exist(self):
        for parent, leaves in RULES["directories"].items():
            for leaf in leaves:
                with self.subTest(path=f"{parent}/{leaf}"):
                    self.assertTrue((ROOT / parent / leaf).is_dir())

    def test_project_references_follow_the_scaffold_rules(self):
        solution = ET.parse(ROOT / "BusinessForge.slnx")
        solution_paths = {node.attrib["Path"] for node in solution.iter("Project")}
        for name, expected in RULES["projectReferences"].items():
            with self.subTest(project=name):
                rel = f"src/{name}/{name}.csproj"
                self.assertIn(rel, solution_paths)
                project = ROOT / rel
                actual = {
                    (project.parent / node.attrib["Include"].replace("\\", "/")).resolve()
                    for node in ET.parse(project).iter("ProjectReference")
                }
                self.assertEqual(actual, {
                    ROOT / f"src/{dependency}/{dependency}.csproj" for dependency in expected
                })

    def test_build_entrypoints_have_not_moved(self):
        for entrypoint in RULES["activeEntryPoints"]:
            with self.subTest(entrypoint=entrypoint):
                self.assertTrue((ROOT / entrypoint).is_file())

    def test_feature_files_are_in_their_owners_and_entrypoints_are_unique(self):
        for feature_file in RULES["featureFiles"]:
            with self.subTest(feature=feature_file):
                self.assertTrue((ROOT / feature_file).is_file())
        for legacy in RULES["legacyEntrypoints"]:
            with self.subTest(entrypoint=legacy):
                self.assertFalse((ROOT / legacy).exists())

    def test_composition_root_does_not_inline_routes_again(self):
        entry = (ROOT / "src/BusinessForge.ControlApi/Program.cs").read_text()
        self.assertNotRegex(entry, r"app\.Map(?:Get|Post|Put|Delete|Patch)\(")
        self.assertIn("app.MapControlApiRoutes()", entry)

    def test_http_routes_match_the_known_contract(self):
        import re

        endpoint_folder = ROOT / "src/BusinessForge.ControlApi/Endpoints"
        # Auth group-relative routes remain covered by the .NET authenticated endpoint suite.
        registrations = [
            (method.upper(), path)
            for file in endpoint_folder.glob("*.cs")
            for method, path in re.findall(r'app\.Map(Get|Post|Put|Delete|Patch)\("([^"]+)"',
                                            file.read_text(encoding="utf-8"))
        ]
        self.assertCountEqual(registrations, [tuple(route) for route in RULES["httpRoutes"]])

    def test_studio_imports_only_cross_reviewed_feature_edges(self):
        import re

        src = ROOT / "src/BusinessForge.Studio/src"
        allowed = RULES["allowedStudioFeatureImports"]
        pattern = r"""(?:\bfrom\s*|\bimport\s*\(?\s*)['"](\.[^'"]+)['"]"""
        for file in src.rglob("*"):
            if file.suffix not in (".ts", ".tsx") or file.is_symlink():
                continue
            parts = file.relative_to(src).parts
            for imp in re.findall(pattern, file.read_text(encoding="utf-8")):
                target = (file.parent / imp).resolve()
                with self.subTest(file=file.relative_to(src), imported=imp):
                    self.assertTrue(target.is_relative_to(src), "Relative import escaped Studio source")
                    destination = target.relative_to(src).parts
                    if parts[0] == "shared":
                        self.assertIn(destination[0], ("shared", "generated"))
                    if parts[:2] == ("features", "entity-designer") and destination[0] == "shared":
                        self.assertEqual(destination[:2], ("shared", "ui"),
                                         "Entity designer may use shared UI, not transport")
                    if parts[0] == "features":
                        self.assertNotEqual(destination[0], "app", "Feature must not import the app shell")
                        if destination[0] == "features" and parts[1] != destination[1]:
                            self.assertIn(destination[1], allowed.get(parts[1], []))
