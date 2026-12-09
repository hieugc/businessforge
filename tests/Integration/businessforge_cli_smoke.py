#!/usr/bin/env python3
"""Exercise C-03 against a real SDK; imports no source and changes no databases."""
import gzip
import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLI = ROOT / "scripts/businessforge_cli.py"


def invoke(*args):
    return subprocess.run([sys.executable, str(CLI), *map(str, args)], cwd=ROOT,
                          capture_output=True, text=True, timeout=180)


def check_binlog(path, receipt):
    artifact, = receipt["artifacts"]
    assert artifact["kind"] == "msbuild-binlog"
    payload = path.read_bytes()
    assert artifact["sha256"] == hashlib.sha256(payload).hexdigest()
    assert artifact["sizeBytes"] == len(payload) and gzip.decompress(payload)
    assert path.stat().st_mode & 0o777 == 0o600


def main():
    with tempfile.TemporaryDirectory(prefix="BusinessForge CLI with spaces ") as tmp:
        app = Path(tmp)
        (app / "src").mkdir()
        (app / "tests").mkdir()
        (app / "App.slnx").write_text('<Solution><Project Path="src/Example.csproj"/></Solution>')
        (app / "src/Example.csproj").write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
            '<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
        (app / "src/Example.cs").write_text('public sealed class Example { public int Value => 1; }')
        good_log = app / "passed build;with spaces.binlog"
        assert (good := invoke("build", app, "--binlog", good_log)).returncode == 0, good.stdout or good.stderr
        success = json.loads(good.stdout)
        assert success["sourceScope"] == "build-context-files-v1"
        check_binlog(good_log, success)
        (app / "src/Example.cs").write_text("public sealed class Example { public int Value => ; }")
        report, bad_log = app / "failed-build.json", app / "failed build.binlog"
        assert (failed := invoke("build", app, "--report", report, "--binlog", bad_log)).returncode != 0
        assert "CS1525" in report.read_text(), failed.stdout or failed.stderr
        failure = json.loads(report.read_text())
        assert failure["exitCode"] == failed.returncode and failure["status"] == "Failed"
        assert failure["sourceSha256"] != success["sourceSha256"]
        check_binlog(bad_log, failure)
        previous = good_log.read_bytes()
        blocked = invoke("build", app, "--binlog", good_log)
        assert blocked.returncode != 0 and good_log.read_bytes() == previous
        (app / "tests/Required.Tests.csproj").write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework>'
            '<IsTestProject>true</IsTestProject></PropertyGroup><ItemGroup>'
            '<PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.12.0" />'
            '<PackageReference Include="xunit" Version="2.9.2" />'
            '<PackageReference Include="xunit.runner.visualstudio" Version="3.0.0" />'
            '</ItemGroup></Project>')
        (app / "tests/Required.cs").write_text(
            'using Xunit; public sealed class Cases {'
            '[Fact, Trait("Category","Unit")] public void Pass() => Assert.True(true);'
            '[Fact(Skip="deliberate"), Trait("Category","Integration")] public void Skipped() {} }')
        result = invoke("test", app, "--profile", "unit")
        assert result.returncode == 0, result.stdout or result.stderr
        assert json.loads(result.stdout)["steps"][0]["tests"]["passed"] == 1
        result = invoke("test", app, "--profile", "integration")
        assert result.returncode == 2, result.stdout or result.stderr
        assert "did not pass every test" in json.loads(result.stdout)["stderr"]
        print("PASS C-03: real Release pass/fail binlog SHA, source digest, compiler diagnostics, Unit TRX and required skip rejection.")


if __name__ == "__main__":
    main()
