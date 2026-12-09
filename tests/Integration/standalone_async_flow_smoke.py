#!/usr/bin/env python3
"""Generate an async Flow through the official starter and exercise its standalone Release output."""
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def manifest():
    names = ("Prepare", "PureLeft", "PureRight", "AmbientA", "AmbientB", "Store")
    ids = ("prepare", "left", "right", "ambient-a", "ambient-b", "write")

    def port(item):
        return {"id": item, "name": item, "typeRef": "string", "required": True}

    def method(name):
        effect = "write" if name == "Store" else "read" if name.startswith("Ambient") else "pure"
        inputs = [port("value")] if name == "Prepare" else [port("label")] if name == "Store" else []
        result = {"id": name, "version": "1.0.0", "isAsync": True, "sideEffect": effect,
                  "scope": "workspace", "implementation": "custom", "handlerKey": "methods." + name,
                  "sourcePath": "Custom/" + name + ".cs", "input": inputs}
        if effect != "write":
            result["output"] = port("value")
        return result

    def call(node_id, name):
        node = {"id": node_id, "operator": "executeMethod", "callable": {"id": name, "version": "1.0.0"}}
        if name == "Prepare":
            node["bindings"] = [{"input": "value", "port": "value"}]
        if name == "Store":
            node["bindings"] = [{"input": "label", "node": "prepare", "port": "value"}]
        return node

    reads = ids[1:-1]
    edges = [("entry", "prepare", "next"), ("prepare", "fork", "next"),
             *[("fork", read, "parallel") for read in reads],
             *[(read, "join", "next") for read in reads],
             ("join", "write", "next"), ("write", "end", "next")]
    flow = {"id": "suggestions", "version": "1.1", "inputs": [{"id": "value", "type": "string"}],
            "nodes": [{"id": "entry", "operator": "start"}, {"id": "fork", "operator": "parallel", "join": "join"},
                      {"id": "join", "operator": "join"}, {"id": "end", "operator": "end"},
                      *[call(node_id, name) for node_id, name in zip(ids, names)]],
            "edges": [{"id": f"edge-{i}", "from": start, "to": end, "branch": branch}
                      for i, (start, end, branch) in enumerate(edges)]}
    return {"schemaVersion": "1.0", "project": "flow_probe", "methods": [method(name) for name in names],
            "entities": [{"name": "Book", "fields": [{"name": "Id", "type": "uuid", "required": True}]}],
            "businessFlows": [flow]}


def run(*args, cwd=ROOT, check=True):
    return subprocess.run(args, cwd=cwd, check=check, capture_output=True, text=True, timeout=240,
                          env={**os.environ, "MSBUILDDISABLENODEREUSE": "1", "UseSharedCompilation": "false"})


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def check_generated(app):
    plan = read(app / "generation-plan.json")["plan"]
    flow_files = {output["relativePath"] for output in plan["outputs"]
                  if output["relativePath"].startswith("src/App.Application/Flows/")}
    assert len(flow_files) == 8
    assert all(output["generatorId"] == "backend" and output["required"] for output in plan["outputs"]
               if output["relativePath"] in flow_files)
    report = read(app / "reports/async-flows.json")
    assert report["irDigest"] == plan["manifestDigest"] and not report["routesGenerated"]
    assert report["flows"] == [{"id": "suggestions", "version": "1.1"}]
    assert read(app / "reports/release-build.json")["backend"] == "passed"
    assert read(app / "reports/generation-result.json")["tests"] == "NotRun"
    inventory = read(app / "reports/source-inventory.json")["files"]
    assert flow_files | {"reports/async-flows.json"} <= inventory.keys()
    project = app / "src/App.Application/App.Application.csproj"
    assert "BusinessForge.ModelGen" not in project.read_text()
    return project


def main():
    with tempfile.TemporaryDirectory(prefix="bf-ex03-starter-") as directory:
        root = Path(directory)
        source = root / "flow_probe.json"
        app = root / "application"
        source.write_text(json.dumps(manifest()), encoding="utf-8")
        try:
            run(sys.executable, str(ROOT / "scripts/generate_application.py"),
                str(source), "--output", str(app), "--verify")
            project = check_generated(app)
            probe = root / "probe"
            probe.mkdir()
            (probe / "Probe.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../application/src/App.Application/App.Application.csproj" />
  </ItemGroup>
</Project>
""", encoding="utf-8")
            assert project.exists()
            (probe / "Program.cs").write_bytes(Path(__file__).with_name("standalone_async_flow_probe.cs").read_bytes())
            result = run("dotnet", "run", "--configuration", "Release", "--project", "Probe.csproj", cwd=probe)
            assert "PASS EX-03" in result.stdout, result.stdout + result.stderr
            rejected = root / "rejected"
            negative = run(sys.executable, str(ROOT / "scripts/generate_application.py"),
                           str(ROOT / "business/examples/flows/crm_flow.json"), "--output", str(rejected), check=False)
            assert negative.returncode != 0 and not rejected.exists(), negative.stdout + negative.stderr
            assert "UNSUPPORTED_NODE" in negative.stderr or "FLOW_STARTER_EFFECT_UNSUPPORTED" in negative.stderr, negative.stderr
            print(result.stdout.strip())
            print("PASS: unsupported CRM Flow left no output")
        except subprocess.CalledProcessError as error:
            print(error.stdout or "", file=sys.stderr)
            print(error.stderr or "", file=sys.stderr)
            raise


if __name__ == "__main__":
    main()
