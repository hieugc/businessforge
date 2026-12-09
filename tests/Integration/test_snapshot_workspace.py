"""G-04/G-05: isolated checkout, scoped staging, and commit receipt."""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2] / "scripts"))
from snapshot_workspace import checkout, stage_starter, commit_candidate, create_candidate
from generation_artifacts import inventory

def git(repo,*args):
    return subprocess.run(["git","-C",str(repo),*args],check=True,text=True,capture_output=True).stdout.strip()

class SnapshotTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory()
        self.root=Path(self.tmp.name)
        self.repo=self.root/"origin"
        self.repo.mkdir()
        git(self.repo,"init","--initial-branch=main")
        git(self.repo,"config","user.name","Test")
        git(self.repo,"config","user.email","test@example.invalid")
        (self.repo/"custom.txt").write_text("custom")
        git(self.repo,"add","custom.txt")
        git(self.repo,"commit","-m","base")
        self.base=git(self.repo,"rev-parse","HEAD")
        self.source=self.root/"starter"
        self.source.mkdir()
        (self.source/"reports").mkdir()
        (self.source/"hello.cs").write_text("class Hello {}")
        (self.source/"reports/release-build.json").write_text(json.dumps({"configuration":"Release","backend":"passed","frontend":"passed"}))
        (self.source/"reports/architecture-report.json").write_text(json.dumps({"status":"Passed"}))
        (self.source/"reports/source-inventory.json").write_text(json.dumps(inventory(self.source)))

    def tearDown(self): self.tmp.cleanup()

    def test_candidate_is_isolated_and_does_not_push(self):
        work=self.root/"job"
        checkout(str(self.repo),self.base,work)
        git(work,"config","user.name","Test")
        git(work,"config","user.email","test@example.invalid")
        staged=stage_starter(work,self.source,"generated-apps/crm")
        self.assertTrue(staged["diffSha256"])
        receipt=commit_candidate(work,self.base,staged["diffSha256"],"BF-CRM-000001")
        self.assertEqual(receipt["status"],"CandidateCreated")
        self.assertEqual(git(self.repo,"rev-parse","HEAD"),self.base)
        self.assertIn("BusinessForge-Generation-ID: BF-CRM-000001",git(work,"log","-1","--format=%B"))
        self.assertEqual((work/"custom.txt").read_text(),"custom")

    def test_dirty_checkout_and_existing_destination_fail(self):
        work=self.root/"job"
        checkout(str(self.repo),self.base,work)
        (work/"custom.txt").write_text("edited")
        with self.assertRaises(ValueError): stage_starter(work,self.source,"generated-apps/crm")
        git(work,"checkout","--","custom.txt")
        with self.assertRaises(ValueError): stage_starter(work,self.source,"custom.txt")

    def test_changed_base_rejected(self):
        (self.repo/"next").write_text("change")
        git(self.repo,"add","next")
        git(self.repo,"commit","-m","advance")
        with self.assertRaises(ValueError): checkout(str(self.repo),self.base,self.root/"job")

    def test_ignored_destination_leaves_no_failed_checkout(self):
        (self.repo / ".gitignore").write_text("generated-apps/\n")
        git(self.repo, "add", ".gitignore")
        git(self.repo, "commit", "-m", "ignore generated output")
        base = git(self.repo, "rev-parse", "HEAD")
        work = self.root / "failed"
        with self.assertRaisesRegex(ValueError, "Git-ignored"):
            create_candidate(str(self.repo), base, work, self.source, "generated-apps/crm", "BF-CRM-000001")
        self.assertFalse(work.exists())
        self.assertEqual(git(self.repo, "rev-parse", "HEAD"), base)
        self.assertTrue((self.source / "hello.cs").is_file())

    def test_failed_commit_cleans_only_its_owned_checkout(self):
        successful = self.root / "other-job"
        checkout(str(self.repo), self.base, successful)
        work = self.root / "failed"
        with self.assertRaisesRegex(ValueError, "generation ID"):
            create_candidate(str(self.repo), self.base, work, self.source, "generated-apps/crm", "invalid")
        self.assertFalse(work.exists())
        self.assertTrue(successful.is_dir())
        self.assertEqual(git(successful, "rev-parse", "HEAD"), self.base)
