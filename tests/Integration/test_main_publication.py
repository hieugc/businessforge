"""G-06/G-07: local bare-origin tests; no GitHub credentials or external network."""
import importlib.util
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("main_publication", ROOT / "scripts/main_publication.py")
publisher = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(publisher)

def git(cwd, *args):
    return subprocess.run(["git", "-C", str(cwd), *args], check=True,
                          capture_output=True, text=True).stdout.strip()

class MainPublicationTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="bf-publish-")
        self.root = Path(self.temp.name)
        self.origin, self.local = self.root / "origin.git", self.root / "local"
        git(self.root, "init", "--bare", "--initial-branch=main", str(self.origin))
        git(self.root, "init", "--initial-branch=main", str(self.local))
        self.configure(self.local)
        git(self.local, "remote", "add", "origin", str(self.origin))
        self.base = self.commit(self.local, "base.txt", "base")
        git(self.local, "push", "origin", "main")
        self.candidate = self.commit(self.local, "candidate.txt", "candidate")

    def tearDown(self):
        self.temp.cleanup()

    def configure(self, repo):
        git(repo, "config", "user.name", "BusinessForge Test")
        git(repo, "config", "user.email", "businessforge-test@example.invalid")

    def commit(self, repo, filename, value):
        (repo / filename).write_text(value, encoding="utf-8")
        git(repo, "add", filename)
        git(repo, "commit", "-m", value)
        return git(repo, "rev-parse", "HEAD")

    def advance(self):
        other = self.root / "other"
        git(self.root, "clone", str(self.origin), str(other))
        self.configure(other)
        sha = self.commit(other, "other.txt", "remote advance")
        git(other, "push", "origin", "main")
        return sha

    def test_publish_exact_candidate_then_verify_idempotently(self):
        result = publisher.publish_verified(self.local, self.base, self.candidate, self.candidate)
        self.assertEqual(result["status"], "VerifiedAtHead")
        self.assertEqual(result["observedMainSha"], self.candidate)
        later = self.advance()
        receipt = publisher.inspect(self.local, self.base, self.candidate)
        self.assertEqual(receipt["status"], "VerifiedThenAdvanced")
        self.assertEqual(receipt["observedMainSha"], later)

    def test_stale_base_is_rejected_without_overwriting_remote(self):
        later = self.advance()
        receipt = publisher.publish_verified(self.local, self.base, self.candidate, self.candidate)
        self.assertEqual(receipt["status"], "Conflict")
        self.assertEqual(git(self.origin, "rev-parse", "main"), later)

    def test_verified_commit_must_match_candidate(self):
        with self.assertRaises(ValueError):
            publisher.publish_verified(self.local, self.base, self.candidate, self.base)
        self.assertEqual(git(self.origin, "rev-parse", "main"), self.base)

    def test_push_url_must_match_fetch_url(self):
        git(self.local, "remote", "set-url", "--push", "origin", str(self.root / "wrong.git"))
        with self.assertRaises(ValueError):
            publisher.inspect(self.local, self.base, self.candidate)

if __name__ == "__main__":
    unittest.main()
