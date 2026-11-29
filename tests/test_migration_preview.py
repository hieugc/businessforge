"""Initial EF migration preview contract; no database update."""
import sys
import tempfile
import unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1] / "scripts"))
import migration_preview as migration
from migration_preview import migration_commands, validate_sql

class MigrationPreviewTests(unittest.TestCase):
    def test_commands_never_apply_or_connect_to_database(self):
        commands = migration_commands("CrmDbContext",Path("src/App.Infrastructure/App.Infrastructure.csproj"),Path("src/App.Web/App.Web.csproj"))
        self.assertTrue(any(c[2:4] == ["migrations","add"] for c in commands))
        self.assertTrue(any(c[2:4] == ["migrations","script"] and "--idempotent" in c for c in commands))
        self.assertFalse(any("update" in c or "database" in c for c in commands))
        self.assertTrue(all("--configuration" in c and "Release" in c for c in commands if c[:2] == ["dotnet","ef"]))

    def test_sql_is_content_addressed_and_never_auto_approved(self):
        result = validate_sql(b"CREATE TABLE example (id uuid);")
        self.assertEqual(len(result["sqlSha256"]),64)
        self.assertFalse(result["canApply"])
        self.assertEqual(result["status"],"ReviewRequired")
        self.assertNotEqual(result["sqlSha256"],validate_sql(b"CREATE TABLE example (id uuid); ")["sqlSha256"])

    def test_dotnet_ef_tool_rolls_forward_from_legacy_runtime_on_arm64_runner(self):
        from unittest.mock import patch
        with patch.object(migration.subprocess, "run") as process:
            process.return_value.stdout = "Entity Framework Core .NET Command-line Tools 10.0.3"
            migration.run(["dotnet", "ef", "--version"], Path("."))
            env = process.call_args.kwargs["env"]
            self.assertEqual(env["DOTNET_ROLL_FORWARD"], "Major")

    def test_empty_sql_rejected(self):
        with self.assertRaises(ValueError):
            validate_sql(b"  \n")
