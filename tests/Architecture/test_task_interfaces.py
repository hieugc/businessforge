"""Ensure open task IDs are linked to real source declarations, not only a document."""
import json
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]
OWNERS = (
    ROOT / "src" / "BusinessForge.Application",
    ROOT / "src" / "BusinessForge.ModelGen",
    ROOT / "src" / "BusinessForge.Studio" / "src",
    ROOT / "scripts" / "contracts",
)
MARKER = re.compile(r"^\s*(?://|#)\s*Tasks:\s*(.+?)\s*$")
TASK = re.compile(r"\b[A-Z]{1,3}-\d{2}\b")
DECLARATION = re.compile(r"\b(?:interface|record|class|type|enum)\s+[A-Za-z_]")
PYTHON_TYPE_ALIAS = re.compile(r"[A-Za-z_]\w*\s*=\s*Literal\s*\[")
SKIP_PARTS = {"bin", "obj", "node_modules", "templates", "generated", "__pycache__"}


class TaskInterfacesTest(unittest.TestCase):
    def test_open_task_ids_point_to_contract_declarations(self):
        registry = {t["id"]: t["status"] for t in
                    json.loads((ROOT / "tasks" / "tasks.json").read_text(encoding="utf-8"))["tasks"]}
        covered = set()
        for owner in OWNERS:
            for path in owner.rglob("*"):
                if path.suffix not in {".cs", ".ts", ".py"} or SKIP_PARTS.intersection(path.relative_to(owner).parts):
                    continue
                lines = path.read_text(encoding="utf-8-sig").splitlines()
                for pos, line in enumerate(lines):
                    match = MARKER.fullmatch(line)
                    if not match:
                        continue
                    ids = set(TASK.findall(match.group(1)))
                    with self.subTest(path=path.relative_to(ROOT), line=pos + 1):
                        self.assertTrue(ids, "Task marker is empty")
                        self.assertFalse(ids - registry.keys(), "Unknown task ID")
                        next_lines = []
                        for following in lines[pos + 1:pos + 15]:
                            if MARKER.fullmatch(following):
                                break
                            if following.strip() and not following.lstrip().startswith(("//", "#", "*", "[", "@")):
                                next_lines.append(following.strip())
                        first = next_lines[0] if next_lines else ""
                        self.assertTrue(DECLARATION.search(first) or (
                            path.suffix == ".py" and PYTHON_TYPE_ALIAS.match(first)),
                                        "Task marker must precede an actual typed declaration")
                        covered.update(ids)
        open_tasks = {task for task, status in registry.items() if status != "DONE"}
        self.assertFalse(open_tasks - covered, "Open tasks missing source contracts: " +
                         ", ".join(sorted(open_tasks - covered)))


if __name__ == "__main__":
    unittest.main()
