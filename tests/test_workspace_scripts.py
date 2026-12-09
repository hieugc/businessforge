import os
import subprocess
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class WorkspaceScriptTests(unittest.TestCase):
    def test_ef_fixture_uses_physical_paths_when_invoked_via_a_symlink(self):
        with tempfile.TemporaryDirectory() as tmp:
            physical = Path(tmp).resolve()
            alias = physical / "checkout"
            alias.symlink_to(ROOT, target_is_directory=True)
            tool_dir = physical / "bin"
            tool_dir.mkdir()
            for tool in ("dotnet", "python3"):
                shim = tool_dir / tool
                shim.write_text('#!/bin/sh\nprintf "%s\\n" "$@"\n')
                shim.chmod(0o755)
            result = subprocess.run(
                ["bash", str(alias / "scripts/generate_ef_test_fixture.sh")],
                cwd=alias,
                env={**os.environ, "PATH": f"{tool_dir}{os.pathsep}{os.environ['PATH']}"},
                capture_output=True,
                text=True,
                check=True,
            )
            self.assertIn(str(ROOT / "BusinessForge.Build.proj"), result.stdout)
            self.assertNotIn(f"{alias}/", result.stdout)


if __name__ == "__main__":
    unittest.main()
