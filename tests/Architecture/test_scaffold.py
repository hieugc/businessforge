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
