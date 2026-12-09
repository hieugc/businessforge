"""Initial EF migration preview contract; no database update."""
import sys
import tempfile
import unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2] / "scripts"))
import migration_preview as migration
from migration_preview import migration_commands, validate_sql, EF_VERSION

class MigrationPreviewTests(unittest.TestCase):
    def test_commands_never_apply_or_connect_to_database(self):
        commands = migration_commands("CrmDbContext",Path("src/App.Infrastructure/App.Infrastructure.csproj"),Path("src/App.Web/App.Web.csproj"))
        self.assertTrue(any(c[1:3] == ["migrations","add"] for c in commands))
        self.assertTrue(any(c[1:3] == ["migrations","script"] and "--idempotent" in c for c in commands))
        self.assertFalse(any("update" in c or "database" in c for c in commands))
        self.assertTrue(all("--configuration" in c and "Release" in c for c in commands if c[:1] == ["dotnet-ef"]))

    def test_sql_is_content_addressed_and_never_auto_approved(self):
        result = validate_sql(b"CREATE TABLE example (id uuid);")
        self.assertEqual(len(result["sqlSha256"]),64)
        self.assertFalse(result["canApply"])
        self.assertEqual(result["status"],"ReviewRequired")
        self.assertNotEqual(result["sqlSha256"],validate_sql(b"CREATE TABLE example (id uuid); ")["sqlSha256"])

    def test_dotnet_ef_tool_install_pins_net10_runtime_for_arm64_runner(self):
        command = migration.ef_tool_install_command(Path("tools"))
        self.assertIn("--framework", command)
        self.assertEqual(command[command.index("--framework") + 1], "net10.0")
        self.assertEqual(command[command.index("--arch") + 1], "arm64")
        self.assertIn(EF_VERSION, command)

    def test_empty_sql_rejected(self):
        with self.assertRaises(ValueError):
            validate_sql(b"  \n")
