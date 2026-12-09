#!/usr/bin/env python3
"""Generate and verify typed frontend overrides across two app revisions."""
import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

SLOT = "FORGE.PROFILES.LIST.list"
PREVIEW = Path("frontend/src/Custom/extensions.tsx")
BINDING = Path("frontend/src/generated/extension-bindings.ts")

SOURCE = b'''import React from 'react';
import type { ListExtensionProps } from '../extension-contracts';

function ProfileList({ columns, rows }: ListExtensionProps) {
  if (rows.some(row => row.profileKey === 'crash')) throw new Error('test-only render failure');
  return <p>Custom profiles: {columns.join(', ')} ({rows.length})</p>;
}

export const extensions = { 'FORGE.PROFILES.LIST.list': ProfileList };
'''


def read_manifest(source):
    return json.loads(source.read_text(encoding="utf-8"))


def save_manifest(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def main():
    with tempfile.TemporaryDirectory(prefix="bf-frontend-extension-") as directory:
        scratch = Path(directory).resolve()
        manifest = scratch / "forge_profile_catalog.json"
        raw = read_manifest(ROOT / "business/internal/forge_profile_catalog.json")
        assert any(feature["id"] + ".list" == SLOT for feature in raw["features"])
        detail_id = "FORGE.PROFILES.GET"
        raw["features"].append({
            "id": detail_id, "name": "GetArchitectureProfile", "entityId": "ArchitectureProfile",
            "kind": "query", "implementation": "generated",
            "input": [{"id": "profile-id-input", "name": "profileId", "typeRef": "uuid", "required": True}],
            "output": {"id": "profile-detail", "name": "ArchitectureProfile", "typeRef": "ArchitectureProfile",
                       "required": True},
            "api": {"method": "GET", "path": "/api/architecture-profiles/{profileId}",
                    "operationId": "forge_architecture_profiles_get"},
            "steps": ["authorize", "query"],
        })
        raw["grants"].append({"roleId": "Viewer", "featureId": detail_id, "action": "Read",
                              "scopeKind": "workspace"})
        audit = json.loads(json.dumps(raw["features"][0]))
        audit.update(id="FORGE.PROFILES.AUDIT", name="AuditArchitectureProfiles",
                     api={"method": "GET", "path": "/api/architecture-profiles-audit",
                          "operationId": "forge_architecture_profiles_audit"})
        raw["features"].append(audit)
        raw["roles"].append({"id": "Auditor", "parents": []})
        raw["grants"].append({"roleId":"Auditor", "featureId":audit["id"], "action":"List", "scopeKind":"workspace"})
        save_manifest(manifest, raw)
        first = generate(manifest, scratch / "first")
        assert "Custom/extensions" not in (first / BINDING).read_text()
        assert not (first / "frontend/src/EditForm.tsx").exists(), "read-only manifest emitted an editor"
        custom = first / PREVIEW
        custom.parent.mkdir()
        custom.write_bytes(SOURCE)

        # Preserve source content while changing a manifest field's display name.
        field = next(field for field in raw["entities"][0]["fields"] if field["name"] == "DeploymentTopology")
        field["name"] = "Topology"
        save_manifest(manifest, raw)
        try:
            generate(manifest, scratch / "unverified", previous=first)
        except ValueError as error:
            assert "require generation with --verify" in str(error)
        else:
            raise AssertionError("Custom bindings should require verified generation")
        assert not (scratch / "unverified").exists()
        second = generate(manifest, scratch / "second", previous=first, verify=True)
        assert custom.read_bytes() == (second / PREVIEW).read_bytes() == SOURCE
        assert "defineExtensions(extensions)" in (second / BINDING).read_text()
        metadata = (second / "frontend/src/generated/queries.ts").read_text()
        assert '"Topology"' in metadata and '"DeploymentTopology"' not in metadata

        browser = os.environ.get("BF_SMOKE_PLAYWRIGHT_MODULE")
        if browser:
            # Vite writes optimizer state. Never run it on the published
            # snapshot that is about to be used as regeneration input.
            browser_copy = scratch / "browser"
            shutil.copytree(second / "frontend", browser_copy)
            subprocess.run(["node", str(ROOT / "tests/E2E/frontend-extension-browser-smoke.cjs"),
                            str(browser_copy)], cwd=ROOT, check=True, timeout=90)

        # The same custom bytes are incompatible once that query no longer
        # exposes a slot. A verified publication must leave no destination.
        raw["features"] = []
        raw["grants"] = []
        save_manifest(manifest, raw)
        try:
            generate(manifest, scratch / "removed-slot", previous=second, verify=True)
        except (ValueError, RuntimeError, subprocess.CalledProcessError) as error:
            detail = str(error) + str(getattr(error, "stdout", "")) + str(getattr(error, "stderr", ""))
            assert "extension-bindings" in detail and SLOT in detail, detail
        else:
            raise AssertionError("Deleted slot passed Release verification")
        assert not (scratch / "removed-slot").exists()

        # A custom source may not replace generated owner paths.
        original = (second / BINDING).read_bytes()
        (second / BINDING).write_bytes(original + b"// forbidden generated-source modification\n")
        try:
            generate(manifest, scratch / "override", previous=second)
        except ValueError as error:
            assert "Previous generated source differs from its inventory" in str(error)
        else:
            raise AssertionError("Modified generated owner path passed regeneration")
        assert not (scratch / "override").exists()
        print("PASS: frontend extension byte carry-forward, typed missing-slot rejection, and generated ownership guard.")


if __name__ == "__main__":
    main()
