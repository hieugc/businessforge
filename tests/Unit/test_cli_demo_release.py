"""Unit tests verifying V-01/V-03, T-02/T-04/T-06, and C-02/C-04/C-06 dotnet tool harnesses."""

import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class DotnetToolsVerificationTests(unittest.TestCase):
    def _run_tool_verify(self, project_rel: str, expected_text: str) -> None:
        proc = subprocess.run(
            ["dotnet", "run", "--project", str(ROOT / project_rel), "--configuration", "Release", "--", "--verify"],
            cwd=ROOT,
            capture_output=True,
            text=True,
            check=False,
        )
        self.assertEqual(proc.returncode, 0, f"{project_rel} failed:\nSTDOUT:\n{proc.stdout}\nSTDERR:\n{proc.stderr}")
        self.assertIn(expected_text, proc.stdout)

    def test_symbol_index_v01_v03(self) -> None:
        self._run_tool_verify("tools/BusinessForge.SymbolIndex/BusinessForge.SymbolIndex.csproj", "V-01/V-03 verification passed")

    def test_testgen_t02_t04_t06(self) -> None:
        self._run_tool_verify("tools/BusinessForge.TestGen/BusinessForge.TestGen.csproj", "T-02/T-04/T-06 verification passed")

    def test_cli_c02_c06(self) -> None:
        self._run_tool_verify("tools/BusinessForge.Cli/BusinessForge.Cli.csproj", "C-02/C-06 verification passed")

    def test_apphost_c04(self) -> None:
        self._run_tool_verify("tools/BusinessForge.AppHost/BusinessForge.AppHost.csproj", "C-04 verification passed")


if __name__ == "__main__":
    unittest.main()
