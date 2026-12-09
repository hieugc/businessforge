#!/usr/bin/env python3
"""D-03 real EF CLI smoke using generated CRM source. No database is contacted."""
import copy
import json
import os
import re
import subprocess
import shutil
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate
from migration_preview import prepare, EF_VERSION, ef_tool_install_command

def main():
    with tempfile.TemporaryDirectory(prefix="bf-migration-smoke-") as directory:
        root = Path(directory)
        tools = root / "tools"
        subprocess.run(ef_tool_install_command(tools), check=True, cwd=ROOT)
        os.environ["PATH"] = str(tools) + os.pathsep + os.environ.get("PATH", "")
        assert Path(shutil.which("dotnet-ef")).resolve() == (tools / "dotnet-ef").resolve()
        source = ROOT / "business/projects/crm.json"
        edited = copy.deepcopy(json.loads(source.read_text()))
        lead = next(entity for entity in edited["entities"] if entity["name"] == "Lead")
        lead["fields"].append({"name": "MigrationNote", "type": "string",
                               "required": False, "id": "lead-migration-note"})
        input_dir = root / "input"
        input_dir.mkdir()
        changed = input_dir / "crm.json"
        changed.write_text(json.dumps(edited))
        original = generate(source, root / "original")
        updated = generate(changed, root / "updated")
        initial = prepare(original, root / "initial")
        added = prepare(updated, root / "added", initial)
        unchanged = prepare(updated, root / "unchanged", added)
        removed = prepare(original, root / "removed", added)
        read = lambda bundle: json.loads((bundle / "migration-review.json").read_text())
        first, second, noop, third = map(read, (initial, added, unchanged, removed))
        assert first["baseMigrationId"] is None
        assert second["baseMigrationId"] == first["migrationId"]
        assert second["migrationIds"] == [first["migrationId"], second["migrationId"]]
        assert re.search(r'ADD\s+(?:COLUMN\s+)?"?MigrationNote"?\s', (added / "initial.sql").read_text(), re.I)
        assert noop["status"] == "NoChanges" and noop["migrationId"] is None
        assert not (unchanged / "initial.sql").exists()
        assert not (unchanged / "Migrations").exists()
        assert third["baseMigrationId"] == second["migrationId"]
        assert re.search(r'DROP\s+COLUMN\s+"?MigrationNote"?', (removed / "initial.sql").read_text(), re.I)
        assert any(r["severity"] == "high" for r in third["risks"])
        for receipt in (first, second, noop, third):
            assert receipt["canApply"] is False
        print(json.dumps({"status": "Passed", "initial": first["migrationId"],
                          "incremental": second["migrationId"], "unchanged": noop["status"],
                          "destructive": third["migrationId"], "databaseApplied": False}, indent=2))

if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as exc:
        print(exc.stdout or "", file=sys.stderr)
        print(exc.stderr or "", file=sys.stderr)
        raise
