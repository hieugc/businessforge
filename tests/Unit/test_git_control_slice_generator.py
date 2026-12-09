import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

import generate_git_control_slice as gen  # noqa: E402


class GitControlSliceGeneratorTests(unittest.TestCase):
    def test_generation_is_deterministic_and_matches_checked_in_output(self):
        first = gen.render_all()
        second = gen.render_all()
        self.assertEqual(first, second)
        self.assertEqual(len(first), 2)
        for path, expected in first.items():
            self.assertTrue(path.is_file(), f"Missing generated file: {path}")
            self.assertEqual(path.read_text(encoding="utf-8"), expected)

    def test_secret_field_in_response_is_rejected_before_generation(self):
        spec = json.loads(gen.SPEC.read_text(encoding="utf-8"))
        spec["slices"][0]["responseFields"].append({"name": "token", "type": "string"})
        with tempfile.TemporaryDirectory() as tmp:
            bad = Path(tmp) / "bad.json"
            bad.write_text(json.dumps(spec), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "Secret field"):
                gen.render_all(bad)


if __name__ == "__main__":
    unittest.main()
