#!/usr/bin/env python3
"""AR-04: the official Release generator blocks a compilable semantic layer violation."""
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

from generate_application import generate, run

SOURCE = """
using Data = BusinessForge.Generated.Persistence.InventoryDbContext;

namespace App.Web.Custom;
internal static class NonConformingQueries
{
    internal static Data Create(Microsoft.EntityFrameworkCore.DbContextOptions<Data> options) =>
        new(
            options);
}
"""


class StarterArchitectureConformanceSmoke(unittest.TestCase):
    def test_buildable_alias_and_target_typed_new_block_release_publication(self):
        manifest = ROOT / "business/projects/inventory.json"
        with tempfile.TemporaryDirectory(prefix="bf-starter-ar04-") as directory:
            work = Path(directory).resolve()
            previous = generate(manifest, work / "previous")
            unverified = json.loads((previous / "reports/architecture-report.json").read_text())
            self.assertEqual(unverified["status"], "NotRun")
            self.assertEqual(unverified["structuralStatus"], "Passed")
            self.assertEqual(unverified["semanticAnalysis"]["status"], "NotRun")
            before = (previous / "reports/source-inventory.json").read_bytes()
            custom = previous / "src/App.Web/Custom/NonConformingQueries.cs"
            custom.parent.mkdir(exist_ok=True)
            custom.write_text(SOURCE)
            source_digest = hashlib.sha256(custom.read_bytes()).hexdigest()

            independently_buildable = work / "plain-release"
            shutil.copytree(previous, independently_buildable)
            run("dotnet", "build", "App.slnx", "--configuration", "Release",
                cwd=independently_buildable, workspace=independently_buildable)

            rejected = work / "rejected"
            with self.assertRaises(subprocess.CalledProcessError) as failure:
                generate(manifest, rejected, previous=previous, verify=True)
            diagnostic = failure.exception.stdout + failure.exception.stderr
            self.assertIn("BFARC0002", diagnostic)
            self.assertRegex(diagnostic, r"NonConformingQueries\.cs\(8,\d+\)")
            self.assertFalse(rejected.exists())
            self.assertEqual((previous / "reports/source-inventory.json").read_bytes(), before)
            self.assertEqual(hashlib.sha256(custom.read_bytes()).hexdigest(), source_digest)


if __name__ == "__main__":
    unittest.main()
