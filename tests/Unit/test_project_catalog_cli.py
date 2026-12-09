"""C-01: local typed catalog adapter and explicit loopback transport."""
import json
import subprocess
import sys
import tempfile
import threading
import unittest
from concurrent.futures import ThreadPoolExecutor
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from contracts.git_cli import CheckoutImportRequest
from project_catalog_cli import LocalProjectCatalog, LoopbackProjectCatalog, read_manifest_for_import


class LocalCatalogAdapterTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="bf-catalog-adapter-")
        self.addCleanup(temporary.cleanup)
        self.base = Path(temporary.name).resolve()
        self.root = self.base / "catalog"
        self.catalog = LocalProjectCatalog()

    def test_duplicate_race_exclusively_publishes_complete_manifest(self):
        start = threading.Barrier(2)

        def write(name):
            start.wait(timeout=3)
            try:
                return self.catalog.create_project(self.root, "race", name)
            except FileExistsError:
                return None

        with ThreadPoolExecutor(2) as workers:
            results = list(workers.map(write, ["First candidate", "Second candidate"]))
        self.assertEqual(sum(item is not None for item in results), 1)
        target, = list(self.root.iterdir())
        payload = json.loads(target.read_bytes())
        self.assertIn(payload["name"], {"First candidate", "Second candidate"})
        self.assertEqual(self.catalog.list_projects(self.root)[0]["project"], "race")

    def test_bad_hash_fails_before_read_and_reviewed_bytes_are_read_once(self):
        source = self.base / "checkout"
        subprocess.run(["git", "init", "-q", str(source)], check=True)
        path = source / "business.json"
        payload = b'{"schemaVersion":"1.0","project":"example","entities":[]}\n'
        path.write_bytes(payload)
        request = CheckoutImportRequest(source, self.root, Path("business.json"))
        preview = self.catalog.inspect_checkout(request)
        self.assertFalse(self.root.exists())
        with patch("project_catalog_cli.read_manifest_for_import", wraps=read_manifest_for_import) as read:
            with self.assertRaisesRegex(ValueError, "64 lowercase hexadecimal"):
                self.catalog.inspect_checkout(CheckoutImportRequest(
                    source, self.root, request.manifest_relative, reviewed_sha256="not-hex"))
            read.assert_not_called()
            result = self.catalog.inspect_checkout(CheckoutImportRequest(
                source, self.root, request.manifest_relative, reviewed_sha256=preview["manifestSha256"]))
            self.assertEqual(result["status"], "Imported")
            read.assert_called_once()
        self.assertEqual(Path(result["path"]).read_bytes(), payload)
        self.assertEqual(path.read_bytes(), payload)

    def test_normal_cli_lists_json_array_and_exits_successfully(self):
        self.catalog.create_project(self.root, "alpha", "Alpha")
        result = subprocess.run(
            [sys.executable, str(ROOT / "scripts/businessforge_cli.py"), "projects", "list",
             "--root", str(self.root)], capture_output=True, text=True, check=False)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual([project["project"] for project in json.loads(result.stdout)], ["alpha"])

    def test_symbolic_catalog_root_is_rejected_for_read_and_write(self):
        real = self.base / "elsewhere"
        real.mkdir()
        self.root.symlink_to(real, target_is_directory=True)
        with self.assertRaisesRegex(ValueError, "symbolic link"):
            self.catalog.list_projects(self.root)
        with self.assertRaisesRegex(ValueError, "symbolic link"):
            self.catalog.create_project(self.root, "example", "Example")
        self.assertEqual(list(real.iterdir()), [])


class LoopbackCatalogAdapterTests(unittest.TestCase):
    def test_refuses_non_literal_origins_and_malformed_tokens(self):
        for origin in ("https://127.0.0.1:9000", "http://localhost:9000", "http://127.0.0.1:9000/api",
                       "http://127.0.0.1:9000@remote.invalid", "http://remote.invalid:9000",
                       "http://127.0.0.1:65536"):
            with self.subTest(origin=origin), self.assertRaisesRegex(ValueError, "127.0.0.1"):
                LoopbackProjectCatalog(origin, "existing-token")
        with self.assertRaisesRegex(ValueError, "BF_CONTROL_API_TOKEN"):
            LoopbackProjectCatalog("http://127.0.0.1:9000", "bad\r\ntoken")

    def test_real_loopback_transport_maps_contract_without_following_redirects(self):
        hits = []

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, *_):
                pass

            def complete(self, status, body=None):
                self.send_response(status)
                if status == 302:
                    self.send_header("Location", "/unexpected")
                self.end_headers()
                if body is not None:
                    self.wfile.write(json.dumps(body).encode())

            def do_GET(self):
                hits.append((self.command, self.path, self.headers.get("Authorization")))
                self.complete(self.server.read_status, [self.server.project])

            def do_POST(self):
                payload = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                hits.append((self.command, self.path, self.headers.get("Authorization"), payload))
                self.complete(self.server.create_status, self.server.project)

        with ThreadingHTTPServer(("127.0.0.1", 0), Handler) as server:
            server.project = {"id": "alpha-2", "description": "Example", "entityCount": 0,
                              "file": "/private/path/not-a-cli-output"}
            server.read_status, server.create_status = 200, 201
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            try:
                adapter = LoopbackProjectCatalog(f"http://127.0.0.1:{server.server_port}", "existing-token")
                root = Path("/no-local-catalog")
                self.assertEqual(adapter.list_projects(root),
                                 [{"project": "alpha-2", "description": "Example", "entityCount": 0,
                                   "path": "/api/projects/alpha-2"}])
                self.assertEqual(adapter.create_project(root, "alpha-2", "Alpha 2"),
                                 {"path": "/api/projects/alpha-2"})
                server.create_status = 409
                with self.assertRaises(FileExistsError):
                    adapter.create_project(root, "alpha-2", "Alpha 2")
                server.read_status = 302
                with self.assertRaisesRegex(ValueError, "HTTP 302"):
                    adapter.list_projects(root)
                self.assertEqual(len(hits), 4)
                self.assertTrue(all(hit[1:3] == ("/api/projects", "Bearer existing-token") for hit in hits))
                self.assertEqual(hits[1][3], {"slug": "alpha-2", "name": "Alpha 2", "description": ""})
            finally:
                server.shutdown()
                thread.join(timeout=2)


if __name__ == "__main__":
    unittest.main()
