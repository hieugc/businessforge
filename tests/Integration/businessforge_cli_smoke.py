#!/usr/bin/env python3
"""Exercise C-03 against a real SDK; imports no source and changes no databases."""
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
        assert (good := invoke("build", app)).returncode == 0, good.stdout or good.stderr
        (app / "src/Example.cs").write_text("public sealed class Example { public int Value => ; }")
        report = app / "failed-build.json"
        assert (failed := invoke("build", app, "--report", report)).returncode != 0
        assert "CS1525" in report.read_text(), failed.stdout or failed.stderr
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
        print("PASS C-03: real Release build with spaces, compiler diagnostics, passing Unit TRX and required skip rejection.")


if __name__ == "__main__":
    main()
