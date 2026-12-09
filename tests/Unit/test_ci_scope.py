"""CI impact selection keeps main and unclassified changes on the full gate."""
import importlib.util
from pathlib import Path
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("ci_scope", ROOT / "scripts/quality/ci_scope.py")
SCOPE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(SCOPE)
STUDIO = "src/BusinessForge.Studio/"
MODEL = STUDIO + "src/features/entity-designer/EntityDesigner.tsx"
GENERATION = STUDIO + "src/features/generation/GenerationExplorer.tsx"


class CiScopeTests(unittest.TestCase):
    def test_new_or_updated_features_select_union(self):
        self.assertEqual(SCOPE.classify([MODEL, GENERATION])[:2],
                         ("studio", ("studio-generation", "studio-model")))
        self.assertEqual(SCOPE.classify([GENERATION])[:2], ("studio", ("studio-generation",)))
        self.assertEqual(SCOPE.classify([STUDIO + "tests/model-draft.test.mjs"])[:2],
                         ("studio", ("studio-model",)))

    def test_shared_or_unknown_change_falls_back_to_full(self):
        for other in ("global.json", "business/projects/crm.json", "AGENTS.md",
                      STUDIO + "src/shared/session-api.ts", STUDIO + "package-lock.json",
                      STUDIO + "src/features/entity-designer/api.generated.ts",
                      "src/BusinessForge.ControlApi/Persistence/MetadataDbContext.cs",
                      "tests/Integration/some-new-test.py"):
            with self.subTest(path=other):
                self.assertEqual(SCOPE.classify([MODEL, other])[0], "full")
        self.assertEqual(SCOPE.classify([])[0], "full")

    def test_main_and_manual_runs_never_narrow(self):
        for event, ref in (("push", "refs/heads/main"), ("workflow_dispatch", "refs/heads/work/ui")):
            self.assertEqual(SCOPE.choose(event, ref, "a"*40, "b"*40)[0], "full")
        self.assertEqual(SCOPE.choose("push", "refs/heads/work/new", "0"*40, "b"*40)[0], "full")

    def test_exact_git_diff_and_move_from_shared(self):
        with tempfile.TemporaryDirectory(prefix="bf-ci-impact-") as d:
            root = Path(d)

            def git(*args):
                return subprocess.check_output(["git", *args], cwd=root, text=True).strip()

            def write(name, value):
                p = root / name
                p.parent.mkdir(parents=True, exist_ok=True)
                p.write_text(value)

            git("init", "-q")
            git("config", "user.name", "Fixture")
            git("config", "user.email", "fixture@example.invalid")
            shared = STUDIO + "src/shared/transport.ts"
            write(shared, "export const transport = 1;\n")
            git("add", ".")
            git("commit", "-qm", "baseline")
            base = git("rev-parse", "HEAD")
            git("update-ref", "refs/remotes/origin/main", base)
            write(MODEL, "export const editor = 1;\n")
            git("add", ".")
            git("commit", "-qm", "add feature")
            scoped = git("rev-parse", "HEAD")
            self.assertEqual(SCOPE.choose("pull_request", "refs/pull/1/merge", base, scoped, root)[:2],
                             ("studio", ("studio-model",)))
            self.assertEqual(SCOPE.choose("push", "refs/heads/work/model", base, scoped, root)[:2],
                             ("studio", ("studio-model",)))
            write(GENERATION, "export const explorer = 1;\n")
            git("add", ".")
            git("commit", "-qm", "update a second feature")
            latest = git("rev-parse", "HEAD")
            self.assertEqual(SCOPE.choose("push", "refs/heads/work/model", scoped, latest, root)[:2],
                             ("studio", ("studio-generation", "studio-model")))
            git("mv", shared, STUDIO + "src/features/entity-designer/transport.ts")
            git("commit", "-qm", "move a shared dependency")
            self.assertEqual(SCOPE.choose("pull_request", "refs/pull/1/merge", scoped, git("rev-parse", "HEAD"), root)[0],
                             "full")
            self.assertEqual(SCOPE.choose("pull_request", "refs/pull/1/merge", base, scoped, root)[0], "full")


if __name__ == "__main__":
    unittest.main()
