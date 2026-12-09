import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]


class QualityGateTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name).resolve()
        self.repo = self.root / "repo"
        self.repo.mkdir()
        self.run_git("init", "-q", "-b", "main")
        self.run_git("config", "user.name", "Fixture")
        self.run_git("config", "user.email", "fixture@example.invalid")

    def invoke(self, *command, cwd=None, env=None):
        return subprocess.run(command, cwd=cwd or self.repo, env=env,
                              text=True, capture_output=True, timeout=60)

    def run_git(self, *command):
        result = self.invoke("git", *command)
        self.assertEqual(result.returncode, 0, result.stderr)
        return result.stdout

    def copy(self, relative):
        target = self.repo / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(ROOT / relative, target)

    def test_fast_reads_only_the_staged_git_blob(self):
        candidate = self.repo / "manifest.json"
        candidate.write_text('{"bad": }')
        self.run_git("add", "manifest.json")
        candidate.write_text('{"already_fixed_in_editor": true}')
        result = self.invoke(sys.executable, str(ROOT / "scripts/quality/fast.py"), "--staged")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("manifest.json:", result.stderr)
        self.run_git("add", "manifest.json")
        result = self.invoke(sys.executable, str(ROOT / "scripts/quality/fast.py"), "--staged")
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_real_commit_is_blocked_by_pre_commit_hook(self):
        self.copy(".githooks/pre-commit")
        self.copy("scripts/quality/fast.py")
        self.copy("scripts/quality/source_size.py")
        self.copy("architecture/rules/source-size.json")
        self.run_git("add", "scripts/quality/source_size.py", "architecture/rules/source-size.json")
        self.run_git("config", "core.hooksPath", ".githooks")
        p = self.repo / "broken.py"
        p.write_text("if\n")
        self.run_git("add", "broken.py")
        result = self.invoke("git", "commit", "-qm", "invalid fixture")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("broken.py:", result.stderr)
        p.write_text("value = 1\n")
        self.run_git("add", "broken.py")
        self.run_git("commit", "-qm", "valid fixture")

    def test_pre_push_verifies_committed_tree_and_blocks_local_bare_remote(self):
        self.copy(".githooks/pre-push")
        self.copy("scripts/quality/fast.py")
        self.copy("scripts/quality/source_size.py")
        self.copy("architecture/rules/source-size.json")
        self.run_git("add", "scripts/quality/source_size.py", "architecture/rules/source-size.json")
        full = self.repo / "scripts/quality/full.sh"
        full.write_text('#!/usr/bin/env bash\nset -eu\ntest ! -e .git\n'
                        'test "$(cat probe.txt)" = expected-commit\n'
                        'test ! -f reject\n')
        probe = self.repo / "probe.txt"
        probe.write_text("expected-commit\n")
        (self.repo / "reject").touch()
        self.run_git("add", "-A")
        self.run_git("commit", "-qm", "fixture with failing gate")
        self.run_git("config", "core.hooksPath", ".githooks")
        remote = self.root / "remote.git"
        check = self.invoke("git", "init", "--bare", "-q", str(remote))
        self.assertEqual(check.returncode, 0, check.stderr)
        self.run_git("remote", "add", "origin", str(remote))
        bad = self.invoke("git", "push", "origin", "main")
        self.assertNotEqual(bad.returncode, 0)
        self.assertIn("verification failed", bad.stderr)
        self.assertFalse((remote / "refs/heads/main").exists())
        (self.repo / "reject").unlink()
        self.run_git("add", "-A")
        self.run_git("commit", "-qm", "fixture with successful gate")
        probe.write_text("unstaged editor value\n")
        self.run_git("push", "origin", "main")
        self.assertEqual((remote / "refs/heads/main").read_text().strip(),
                         self.run_git("rev-parse", "HEAD").strip())
        rewind = self.invoke("git", "push", "--force", "origin", "HEAD^:refs/heads/main")
        self.assertNotEqual(rewind.returncode, 0)
        self.assertIn("non-fast-forward main", rewind.stderr)
        self.assertEqual((remote / "refs/heads/main").read_text().strip(),
                         self.run_git("rev-parse", "HEAD").strip())

    def test_size_hook_checks_index_not_worktree_and_ignores_comments(self):
        self.copy(".githooks/pre-commit")
        self.copy("scripts/quality/fast.py")
        self.copy("scripts/quality/source_size.py")
        self.copy("architecture/rules/source-size.json")
        self.run_git("add", "scripts/quality/source_size.py", "architecture/rules/source-size.json")
        self.run_git("config", "core.hooksPath", ".githooks")
        path = self.repo / "candidate.py"
        path.write_text("value = 1\n" * 401)
        self.run_git("add", "candidate.py")
        # A fixed worktree cannot hide an oversized staged blob.
        path.write_text("# explanation\n" * 450 + "value = 1\n" * 400)
        rejected = self.invoke("git", "commit", "-qm", "oversize staged candidate")
        self.assertNotEqual(rejected.returncode, 0)
        self.assertIn("candidate.py: 401 code lines exceed 400", rejected.stderr)
        self.run_git("add", "candidate.py")
        self.run_git("commit", "-qm", "400 code lines plus comments")

    def test_installer_preserves_existing_hook_configuration(self):
        self.copy(".githooks/pre-commit")
        self.copy(".githooks/pre-push")
        self.copy("scripts/install-git-hooks.sh")
        self.run_git("config", "core.hooksPath", "existing-hooks")
        result = self.invoke("bash", "scripts/install-git-hooks.sh")
        self.assertNotEqual(result.returncode, 0)
        self.assertEqual(self.run_git("config", "core.hooksPath").strip(), "existing-hooks")
        self.run_git("config", "--unset", "core.hooksPath")
        result = self.invoke("bash", "scripts/install-git-hooks.sh")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.run_git("config", "core.hooksPath").strip(), ".githooks")
