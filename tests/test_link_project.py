"""BOOT-03: safely link existing Git projects into the connected-project registry."""
import json
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "scripts/link-project.sh"


class LinkProjectTests(unittest.TestCase):
    def make_businessforge_root(self, directory):
        root = Path(directory)
        (root / "scripts").mkdir()
        (root / "config").mkdir()
        shutil.copyfile(SCRIPT, root / "scripts/link-project.sh")
        config = root / "config/connected-projects.json"
        config.write_text("{}\n", encoding="utf-8")
        return root, config

    def make_git_repo(self, root):
        source = root / "external-repo"
        source.mkdir()
        subprocess.run(["git", "init", "-q", str(source)], check=True)
        subprocess.run(["git", "-C", str(source), "config", "user.name", "BusinessForge Test"], check=True)
        subprocess.run(["git", "-C", str(source), "config", "user.email", "businessforge-test@example.invalid"], check=True)
        (source / "README.md").write_text("# External project\n", encoding="utf-8")
        subprocess.run(["git", "-C", str(source), "add", "README.md"], check=True)
        subprocess.run(["git", "-C", str(source), "commit", "-q", "-m", "initial"], check=True)
        head = subprocess.run(
            ["git", "-C", str(source), "rev-parse", "HEAD"],
            check=True, capture_output=True, text=True,
        ).stdout.strip()
        return source, head

    def run_link(self, root, source, slug):
        return subprocess.run(
            ["bash", str(root / "scripts/link-project.sh"), str(source), slug],
            cwd=root, capture_output=True, text=True,
        )

    def test_local_git_repository_is_linked_and_head_is_recorded(self):
        with tempfile.TemporaryDirectory(prefix="bf-link-project-") as directory:
            root, config_path = self.make_businessforge_root(directory)
            source, head = self.make_git_repo(root)
            result = self.run_link(root, source, "external_crm")
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

            target = root / "connected-projects/external_crm"
            self.assertTrue(target.is_symlink())
            self.assertEqual(target.resolve(), source.resolve())
            entry = json.loads(config_path.read_text(encoding="utf-8"))["external_crm"]
            self.assertEqual(entry["source"], str(source.resolve()))
            self.assertEqual(entry["kind"], "local-link")
            self.assertEqual(entry["worktree"], "connected-projects/external_crm")
            self.assertEqual(entry["headSha"], head)

    def test_duplicate_registry_slug_fails_before_creating_destination(self):
        with tempfile.TemporaryDirectory(prefix="bf-link-duplicate-") as directory:
            root, config_path = self.make_businessforge_root(directory)
            source, _ = self.make_git_repo(root)
            config_path.write_text(json.dumps({"crm": {"kind": "existing"}}), encoding="utf-8")
            result = self.run_link(root, source, "crm")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("already registered", result.stderr)
            self.assertFalse((root / "connected-projects/crm").exists())

    def test_non_git_and_missing_local_paths_fail_without_registry_mutation(self):
        with tempfile.TemporaryDirectory(prefix="bf-link-invalid-") as directory:
            root, config_path = self.make_businessforge_root(directory)
            non_git = root / "not-a-repository"
            non_git.mkdir()
            result = self.run_link(root, non_git, "not_git")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("not inside a Git repository", result.stderr)
            self.assertFalse((root / "connected-projects/not_git").exists())
            self.assertEqual(json.loads(config_path.read_text(encoding="utf-8")), {})

            missing = root / "missing-repository"
            result = self.run_link(root, missing, "missing")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("does not exist", result.stderr)
            self.assertFalse((root / "connected-projects/missing").exists())

    def test_invalid_slug_and_invalid_registry_fail_closed(self):
        with tempfile.TemporaryDirectory(prefix="bf-link-validation-") as directory:
            root, config_path = self.make_businessforge_root(directory)
            source, _ = self.make_git_repo(root)
            result = self.run_link(root, source, "../escape")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Invalid project slug", result.stderr)
            self.assertFalse((root.parent / "escape").exists())

            config_path.write_text("[", encoding="utf-8")
            result = self.run_link(root, source, "valid_slug")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("invalid JSON", result.stderr)
            self.assertFalse((root / "connected-projects/valid_slug").exists())


if __name__ == "__main__":
    unittest.main()
