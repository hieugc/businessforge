"""Keep the interface-first task contracts complete as the backlog evolves."""
import json
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]
DOCS = ROOT / "docs" / "contracts"
GROUPS = {
    "backend-generation": {"BE", "AR"},
    "frontend-studio": {"FE", "ST"},
    "code-visualization": {"V"},
    "execution-testing": {"EX", "T"},
    "git-cli": {"G", "C"},
}
HEADING = re.compile(r"^## ([A-Z]+-\d+)(?:[ \t].*)?$", re.MULTILINE)


class TaskContractsTest(unittest.TestCase):
    def test_all_open_tasks_have_one_contract_and_one_index_entry(self):
        registry = {
            task["id"]: task["status"]
            for task in json.loads((ROOT / "tasks" / "tasks.json").read_text(encoding="utf-8"))["tasks"]
        }
        index = (DOCS / "README.md").read_text(encoding="utf-8")
        documented = {}
        for group, prefixes in GROUPS.items():
            source = (DOCS / f"{group}.md").read_text(encoding="utf-8")
            sections = list(HEADING.finditer(source))
            self.assertTrue(sections, group)
            for i, heading in enumerate(sections):
                task_id = heading.group(1)
                with self.subTest(task=task_id, group=group):
                    self.assertIn(task_id, registry)
                    self.assertIn(task_id.split("-")[0], prefixes)
                    self.assertNotIn(task_id, documented)
                    documented[task_id] = group
                    end = sections[i + 1].start() if i + 1 < len(sections) else len(source)
                    self.assertGreater(len(source[heading.end():end].strip()), 80)
                    anchor = f"({group}.md#{task_id.lower()})"
                    self.assertEqual(index.count(anchor), 1)
        self.assertEqual({task for task, status in registry.items()
                          if status != "DONE" and task not in documented}, set())


if __name__ == "__main__":
    unittest.main()
