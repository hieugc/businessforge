"""BE-01 pinned template normalization preserves architecture without upstream build behavior."""
import copy
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from scaffold_core_projection import CORE, PROFILE, project_files


def plan():
    return {
        "profileId": PROFILE[0],
        "profileVersion": PROFILE[1],
        "projects": [
            {"projectId": role, "relativeRoot": f"src/App.{role}", "namespaceRoot": f"App.{role}",
             "projectKind": "Web" if role == "Web" else "Library", "templateVersion": "10.0.404"}
            for role in CORE
        ],
        "projectReferences": [
            {"fromProject": role, "toProject": target, "referenceKind": "ProjectReference"}
            for role, target in [("Application", "Domain"), ("Infrastructure", "Application"),
                                 ("Infrastructure", "Domain"), ("Web", "Application"), ("Web", "Infrastructure")]
        ],
    }


def upstream():
    refs = {"Application": ["Domain"], "Infrastructure": ["Application", "Shared"],
            "Web": ["Application", "Infrastructure", "ServiceDefaults"]}
    return {
        role: (f'<Project Sdk="Microsoft.NET.Sdk{".Web" if role == "Web" else ""}">'
               '<Import Project="unreviewed.targets" />'
               '<Target Name="Hidden"><Exec Command="do-not-run" /></Target>'
               '<ItemGroup><PackageReference Include="AutoMapper" />'
               + "".join(f'<ProjectReference Include="../{d}/{d}.csproj" />' for d in refs.get(role, []))
               + '</ItemGroup></Project>').encode()
        for role in CORE
    }


class ScaffoldCoreProjectionTests(unittest.TestCase):
    def test_only_pinned_core_layout_and_plan_edges_are_emitted(self):
        documents, receipt = project_files(plan(), upstream())
        self.assertEqual((documents, receipt), project_files(copy.deepcopy(plan()), upstream()))
        self.assertEqual({row["role"] for row in receipt}, set(CORE))
        self.assertEqual(receipt[2]["omittedNonCoreReferences"], ["Shared"])
        self.assertEqual(receipt[3]["omittedNonCoreReferences"], ["ServiceDefaults"])
        all_source = "\n".join(documents.values())
        for forbidden in ("AutoMapper", "PackageReference", "unreviewed.targets", "do-not-run"):
            self.assertNotIn(forbidden, all_source)
        self.assertIn("../App.Domain/App.Domain.csproj", documents["src/App.Infrastructure/App.Infrastructure.csproj"])

    def test_profile_and_path_escape_fail_closed(self):
        invalid = plan()
        invalid["profileVersion"] = "2.0.0"
        with self.assertRaisesRegex(ValueError, "does not support"):
            project_files(invalid, upstream())
        invalid = plan()
        invalid["projects"][0]["relativeRoot"] = "../App.Domain"
        with self.assertRaisesRegex(ValueError, "ownership"):
            project_files(invalid, upstream())

    def test_missing_upstream_core_and_changed_planned_edges_fail(self):
        missing = upstream()
        missing.pop("Application")
        with self.assertRaisesRegex(ValueError, "missing"):
            project_files(plan(), missing)
        invalid = plan()
        invalid["projectReferences"].pop(0)
        with self.assertRaisesRegex(ValueError, "removed"):
            project_files(invalid, upstream())
        wrong = upstream()
        wrong["Application"] = wrong["Application"].replace(b"../Domain/Domain.csproj", b"../../outside.csproj")
        with self.assertRaisesRegex(ValueError, "unexpected upstream"):
            project_files(plan(), wrong)


if __name__ == "__main__":
    unittest.main()
