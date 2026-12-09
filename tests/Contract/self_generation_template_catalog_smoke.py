#!/usr/bin/env python3
"""Verify the isolated second self-generation slice and its declared access."""
import json
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate
from runtime_api_contracts import RESOURCE_CAPABILITIES_OPERATION, RESOURCE_CAPABILITIES_PATH

MANIFEST = ROOT / "business/internal/forge_template_catalog.json"
ROUTE = "/api/templates"
OPERATION = "forge_templates_list"


def check_output(app):
    def read_json(path):
        return json.loads((app / path).read_text(encoding="utf-8"))

    paths = read_json("reports/openapi.json")["paths"]
    assert set(paths) == {ROUTE, RESOURCE_CAPABILITIES_PATH}
    assert all(set(methods) == {"get"} for methods in paths.values())
    grants = paths[RESOURCE_CAPABILITIES_PATH]["get"]
    assert grants["operationId"] == RESOURCE_CAPABILITIES_OPERATION and grants["security"]
    assert paths[ROUTE]["get"]["operationId"] == OPERATION and paths[ROUTE]["get"]["security"]
    result = read_json("reports/generation-result.json")
    assert result["projectId"] == "forge_template_catalog"
    assert result["releaseBuild"] == result["architectureConformance"] == "Passed"
    assert not result["productionReady"]
    capabilities = read_json("reports/runtime-capabilities.json")
    query, = capabilities["queries"]
    assert query["workspaceRoles"] == ["Viewer"] and not query["ownerRoles"]
    assert not capabilities["mutationsEnabled"]

    model, = (app / "src/App.Domain/Generated").glob("*.g.cs")
    assert "class Forge_template_catalogTemplate" in model.read_text()
    context, = (app / "src/App.Infrastructure/Persistence").glob("*DbContext.g.cs")
    assert "Forge_template_catalogTemplate" in context.read_text()
    endpoint = (app / "src/App.Web/BusinessQueryEndpoints.g.cs").read_text()
    assert all(value in endpoint for value in (ROUTE, '.RequireAuthorization()', 'workspace_id', 'IsInRole("Viewer")'))
    frontend = app / "frontend/src"
    assert OPERATION in (frontend / "generated/api-client.ts").read_text()
    assert ROUTE in (frontend / "generated/queries.ts").read_text()
    assert "./generated/queries" in (frontend / "main.tsx").read_text()
    assert any(resource["id"] == "Template" for resource in read_json("frontend/src/generated/resources.json"))
    seed = read_json("reports/seed-fixtures.json")
    row, = [row for batch in seed["profiles"]["demo"]["batches"] for row in batch["rows"]]
    assert row["entityName"] == "Template"
    assert (row["fields"]["Name"], row["fields"]["Version"]) == ("Read-only lookup", "1.0.0")
    return read_json("reports/source-inventory.json")["files"]


def main():
    with tempfile.TemporaryDirectory(prefix="bf-template-catalog-") as directory:
        root = Path(directory)
        first = generate(MANIFEST, root / "first", verify=True)
        second = generate(MANIFEST, root / "second", previous=first, verify=True)
        inventory = check_output(first)
        assert inventory == check_output(second), "The second generation changed source bytes"
        print(f"PASS: Template Catalog Release contract; {len(inventory)} reproducible files")


if __name__ == "__main__":
    main()
