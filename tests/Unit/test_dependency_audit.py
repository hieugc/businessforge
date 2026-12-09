import importlib.util
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("audit_dependencies", ROOT / "scripts/audit_dependencies.py")
audit_dependencies = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(audit_dependencies)


class DependencyAuditTests(unittest.TestCase):
    def test_legacy_nuget_license_url_requires_exact_version_and_url_override(self):
        policy = audit_dependencies.read_json(ROOT / "config/dependency-policy.json")
        overrides = policy["legacyNugetLicenseOverrides"]
        package_folders = [Path.home() / ".nuget/packages"]

        self.assertEqual(
            audit_dependencies.package_nuget_license("System.Configuration.ConfigurationManager", "4.4.0", package_folders, overrides),
            "MIT",
        )
        changed_url_overrides = dict(overrides)
        changed_url_overrides["System.Configuration.ConfigurationManager@4.4.0"] = {
            **overrides["System.Configuration.ConfigurationManager@4.4.0"],
            "licenseUrl": "https://example.invalid/license",
        }
        self.assertIsNone(
            audit_dependencies.package_nuget_license(
                "System.Configuration.ConfigurationManager", "4.4.0", package_folders, changed_url_overrides
            )
        )
        self.assertIsNone(
            audit_dependencies.package_nuget_license("System.Configuration.ConfigurationManager", "4.4.1", package_folders, overrides)
        )

    def test_audit_rejects_missing_unapproved_stale_duplicate_and_unknown_decisions(self):
        policy = {
            "schemaVersion": 1,
            "allowedLicenses": ["MIT"],
            "template": {"version": "10.8.0", "license": "MIT", "decision": "approved", "scope": "build", "rationale": "Pinned."},
            "decisions": [
                {"ecosystem": "npm", "name": "allowed", "version": "1.0.0", "license": "MIT", "scope": "runtime", "decision": "approved", "rationale": "needed"},
                {"ecosystem": "npm", "name": "denied", "version": "1.0.0", "license": "MIT", "scope": "runtime", "decision": "rejected", "rationale": "not allowed"},
                {"ecosystem": "npm", "name": "denied", "version": "1.0.0", "license": "MIT", "scope": "runtime", "decision": "approved", "rationale": "duplicate"},
                {"ecosystem": "npm", "name": "stale", "version": "1.0.0", "license": "MIT", "scope": "runtime", "decision": "approved", "rationale": "unused"},
            ],
        }
        errors = audit_dependencies.audit(
            policy,
            {("npm", "allowed"): "1.0.0", ("npm", "denied"): "1.0.0", ("npm", "untracked"): "1.0.0"},
            {},
            {("runtime", "1.2.0"): None},
        )
        joined = "\n".join(errors)
        self.assertIn("Duplicate direct dependency decision", joined)
        self.assertIn("Unapproved or rationale-less", joined)
        self.assertIn("Stale direct dependency decision", joined)
        self.assertIn("Missing policy decision", joined)
        self.assertIn("Unknown or disallowed resolved license", joined)

    def test_inventory_records_direct_scope_decision_and_resolved_counts(self):
        policy = {
            "schemaVersion": 1,
            "template": {"name": "template", "version": "1.0.0", "license": "MIT"},
            "decisions": [{
                "ecosystem": "npm", "name": "react", "version": "19.0.0", "license": "MIT",
                "scope": "runtime", "decision": "approved", "rationale": "UI runtime",
            }],
        }
        report = audit_dependencies.make_report(
            policy,
            {("npm", "react"): "19.0.0"},
            {("Npgsql", "10.0.0"): "PostgreSQL"},
            {("react", "19.0.0"): "MIT"},
        )
        self.assertEqual(report["directDependencies"][0]["scope"], "runtime")
        self.assertEqual(report["directDependencies"][0]["decision"], "approved")
        self.assertEqual(report["resolvedLicenseCounts"], {"MIT": 1, "PostgreSQL": 1})
        self.assertEqual(len(report["resolvedDependencies"]), 2)

    def test_non_permissive_exception_is_package_version_and_license_scoped(self):
        policy = {
            "schemaVersion": 1,
            "allowedLicenses": ["MIT"],
            "resolvedLicenseExceptions": {
                "npm:dataset@1.0.0": {
                    "license": "CC-BY-4.0", "rationale": "Data-only fixture.", "source": "https://example.org/license"
                }
            },
            "template": {"version": "10.8.0", "license": "MIT", "decision": "approved", "scope": "build", "rationale": "Pinned."},
            "templateDependencyEvidence": {"templateVersion": "10.8.0", "dependencies": []},
            "decisions": [],
        }
        direct = {}
        self.assertEqual(audit_dependencies.audit(policy, direct, {}, {("dataset", "1.0.0"): "CC-BY-4.0"}), [])
        self.assertTrue(audit_dependencies.audit(policy, direct, {}, {("dataset", "1.0.1"): "CC-BY-4.0"}))
        self.assertTrue(audit_dependencies.audit(policy, direct, {}, {("dataset", "1.0.0"): "MIT"}))

    def test_template_pin_must_match_bootstrap_command(self):
        policy = audit_dependencies.read_json(ROOT / "config/dependency-policy.json")
        policy["template"]["version"] = "0.0.1"
        errors = audit_dependencies.audit(policy, {}, {}, {})
        self.assertIn("Template policy pin does not match scripts/init.sh", errors)

    def test_template_probe_checks_generated_references_and_central_version(self):
        import importlib.util

        probe_spec = importlib.util.spec_from_file_location("probe_template_dependencies", ROOT / "scripts/probe_template_dependencies.py")
        probe = importlib.util.module_from_spec(probe_spec)
        probe_spec.loader.exec_module(probe)
        self.assertEqual(probe.TEMPLATE["version"], probe.EVIDENCE["templateVersion"])
        self.assertTrue(any(
            dependency["name"] == "Microsoft.AspNetCore.Identity.EntityFrameworkCore"
            and dependency["version"] == "10.0.5"
            and dependency["scope"] == "runtime"
            and "approved" in dependency["decision"]
            for dependency in probe.EVIDENCE["dependencies"]
        ))

    def test_policy_covers_current_manifests_and_exact_template_pin(self):
        policy = audit_dependencies.read_json(ROOT / "config/dependency-policy.json")
        errors = audit_dependencies.audit(
            policy,
            audit_dependencies.direct_dependencies(),
            audit_dependencies.resolved_nuget(policy),
            audit_dependencies.resolved_npm(),
        )
        self.assertEqual(errors, [])
        self.assertEqual(policy["template"]["version"], "10.8.0")
        self.assertTrue(all(item.get("scope") and item.get("rationale") for item in policy["decisions"]))


if __name__ == "__main__":
    unittest.main()
