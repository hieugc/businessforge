import contextlib
import io
import json
import unittest
import sys
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from Integration import seed_fixture_apply_smoke as smoke


class SeedFixtureApplySmokeTests(unittest.TestCase):
    def test_valid_and_rollback_probes_start_from_unmodified_starter_source(self):
        fixture = Path("src/App.Infrastructure/SeedFixtures/seed-fixtures.json")
        original_lead = "00000000-0000-4000-8000-000000000001"

        def generate(_manifest, app, *, seed_fixture):
            self.assertEqual(seed_fixture, smoke.ROOT / "business/fixtures/crm.json")
            (app / fixture).parent.mkdir(parents=True)
            (app / "src/App.Infrastructure/SeedFixtureApplier.g.cs").write_text("#nullable enable\n")
            (app / fixture).write_text(json.dumps({
                "profiles": {"demo": {"batches": [{"rows": [
                    {"entityName": "Contact", "fields": {"LeadId": original_lead}},
                ]}]}},
            }))

        def write_probe(app, mode):
            probe = app / "tests" / "SeedProbe"
            self.assertFalse(probe.exists(), f"{mode} inherited a previous probe")
            probe.mkdir(parents=True)
            (probe / "build-output.marker").touch()
            fixture_doc = json.loads((app / fixture).read_text())
            row = fixture_doc["profiles"]["demo"]["batches"][0]["rows"][0]
            if mode == "valid":
                self.assertEqual(row["fields"]["LeadId"], original_lead)
            else:
                self.assertNotEqual(row["fields"]["LeadId"], original_lead)
            return f"{mode}\n"

        with mock.patch.object(smoke, "generate", side_effect=generate), \
                mock.patch.object(smoke, "write_probe", side_effect=write_probe), \
                contextlib.redirect_stdout(io.StringIO()) as output:
            smoke.main()
        self.assertEqual(output.getvalue(), "valid\ninvalid\n")
