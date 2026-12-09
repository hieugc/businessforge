import json
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/BusinessForge.Mcp"))

import factory_mcp_server as mcp  # noqa: E402


class McpFactoryToolsTests(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp(prefix="bf-mcp-test-"))
        self.ws_a = self.tmp / "catalog-a"
        self.ws_b = self.tmp / "catalog-b"
        self.ws_a.mkdir()
        self.ws_b.mkdir()
        shutil.copy2(ROOT / "business/projects/crm.json", self.ws_a / "crm.json")
        shutil.copy2(ROOT / "business/projects/inventory.json", self.ws_b / "inventory.json")
        self.service = mcp.LocalFactoryService(
            {"ws-a": self.ws_a, "ws-b": self.ws_b},
            self.tmp / "output",
            ROOT / "tasks/tasks.json",
        )
        self.session_a = {"workspace_id": "ws-a", "actor_id": "actor-a"}
        self.session_b = {"workspace_id": "ws-b", "actor_id": "actor-b"}

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def test_describe_project_returns_compact_descriptor_and_blocks_cross_workspace(self):
        desc = self.service.describe_project("crm", self.session_a)
        self.assertEqual(desc["project"], {"workspace_id": "ws-a", "project_id": "crm"})
        self.assertEqual(desc["entity_count"], 2)
        self.assertEqual(len(desc["manifest_sha256"]), 64)
        self.assertNotIn("entities", desc)

        with self.assertRaises(mcp.McpToolError) as err:
            self.service.describe_project("inventory", self.session_a)
        self.assertEqual(err.exception.code, "NotFound")

        with self.assertRaises(mcp.McpToolError) as auth_err:
            self.service.describe_project("crm", {"workspace_id": "ws-unknown", "actor_id": "actor-a"})
        self.assertEqual(auth_err.exception.code, "Forbidden")

    def test_duplicate_idempotency_key_creates_single_job_and_detects_conflict(self):
        desc = self.service.describe_project("crm", self.session_a)
        req = {"project_id": "crm", "manifest_sha256": desc["manifest_sha256"], "idempotency_key": "gen-1"}

        first = self.service.run_generation(req, self.session_a)
        second = self.service.run_generation(req, self.session_a)
        self.assertEqual(first["job_id"], second["job_id"])
        self.assertEqual(len(self.service._jobs), 1)

        with self.assertRaises(mcp.McpToolError) as conflict:
            self.service.run_generation({**req, "profile_id": "different-profile"}, self.session_a)
        self.assertEqual(conflict.exception.code, "IdempotencyConflict")

        diff = self.service.review_diff(first["job_id"], self.session_a)
        applied = self.service.apply_reviewed(
            first["job_id"], diff["review_sha256"], diff["expected_base_sha"], "apply-1", self.session_a
        )
        self.assertEqual(applied["status"], "Applied")
        again = self.service.apply_reviewed(
            first["job_id"], diff["review_sha256"], diff["expected_base_sha"], "apply-1", self.session_a
        )
        self.assertEqual(again["status"], "AlreadyApplied")

    def test_mcp_json_rpc_exposes_allowlisted_tools_and_mcp_app_resource(self):
        tools = mcp.handle_rpc({"jsonrpc": "2.0", "id": 1, "method": "tools/list"}, self.service, self.session_a)
        names = [t["name"] for t in tools["result"]["tools"]]
        self.assertEqual(names, ["describe_project", "run_generation", "review_diff", "apply_reviewed"])

        res = mcp.handle_rpc(
            {"jsonrpc": "2.0", "id": 2, "method": "resources/read", "params": {"uri": mcp.APP_URI}},
            self.service,
            self.session_a,
        )
        content = res["result"]["contents"][0]
        self.assertEqual(content["mimeType"], "text/html;profile=mcp-app")
        self.assertIn("BusinessForge Factory", content["text"])

        blocked = mcp.handle_rpc(
            {"jsonrpc": "2.0", "id": 3, "method": "tools/call", "params": {"name": "exec_shell", "arguments": {"cmd": "rm -rf"}}},
            self.service,
            self.session_a,
        )
        self.assertEqual(blocked["error"]["code"], -32601)


if __name__ == "__main__":
    unittest.main()
