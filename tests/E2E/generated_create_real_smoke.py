#!/usr/bin/env python3
"""Exercise generated React and C# create/edit artifacts with disposable PostgreSQL."""
import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tests/Integration"))
from template_catalog_runtime_smoke import PROJECT, PROGRAM

BROWSER_PROGRAM = """
using var browser = new System.Diagnostics.Process();
browser.StartInfo.FileName = "node";
browser.StartInfo.ArgumentList.Add(Environment.GetEnvironmentVariable("BF_SMOKE_BROWSER_SCRIPT")!);
browser.StartInfo.ArgumentList.Add(Path.GetFullPath("../app/frontend"));
browser.StartInfo.Environment["BF_SMOKE_API_URL"] = app.Urls.Single();
if (!browser.Start()) throw new InvalidOperationException("Could not start Chromium smoke.");
using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(75)))
{
    try { await browser.WaitForExitAsync(deadline.Token); }
    catch (OperationCanceledException)
    {
        browser.Kill(entireProcessTree: true);
        throw;
    }
}
Check(browser.ExitCode == 0, "Chromium smoke failed");
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Forge_template_validationDbContext>();
    var count = await db.Database.SqlQuery<int>(
        $"SELECT count(*)::int AS \\"Value\\" FROM \\"Template\\" WHERE \\"Name\\" = {"Browser authorized edit"} AND \\"Version\\" = {"2.0.0"}"
    ).SingleAsync();
    var total = await db.Database.SqlQueryRaw<int>(
        "SELECT count(*)::int AS \\"Value\\" FROM \\"Template\\"").SingleAsync();
    Check(count == 1 && total == 2, "Expected only demo row and one authorized browser insert then update");
}
Console.WriteLine("PASS: disposable PostgreSQL contains demo plus exactly one authorized browser insert and its committed update.");
"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("application", type=Path)
    source = parser.parse_args().application.resolve(strict=True)
    program = PROGRAM.replace("Forge_template_catalogDbContext", "Forge_template_validationDbContext")
    program = program.replace('new PostgreSqlBuilder("postgres:17-alpine").Build()',
                              'new PostgreSqlBuilder("postgres:17-alpine").WithPassword(Guid.NewGuid().ToString("N")).Build()')
    program = "using Microsoft.AspNetCore.DataProtection;\n" + program
    program = program.replace("builder.Services.AddAuthorization();",
                              "builder.Services.AddAuthorization();\nbuilder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();")
    program = program.replace('or "wrong-workspace"))', 'or "wrong-workspace" or "editor"))')
    program = program.replace('mode == "wrong-role" ? "Editor" : "Viewer"',
                              'mode == "editor" ? "Editor" : mode == "wrong-role" ? "Other" : "Viewer"')
    program = program.replace('var mode = Request.Headers["X-Probe-Auth"].ToString();',
                              '''var mode = Request.Headers["X-Probe-Auth"].ToString();
        var bearer = Request.Headers.Authorization.ToString();
        if (bearer.StartsWith("Bearer ", StringComparison.Ordinal)) mode = bearer[7..];''')
    marker = "sealed class ProbeAuth("
    assert program.count(marker) == 1
    program = program.replace(marker, BROWSER_PROGRAM + "\n" + marker)
    with tempfile.TemporaryDirectory(prefix="bf-generated-create-real-") as directory:
        root = Path(directory)
        # Preserve the source snapshot. Build/dev outputs go into the disposable copy.
        shutil.copytree(source, root / "app", ignore=shutil.ignore_patterns("node_modules", "bin", "obj", "dist"))
        probe = root / "probe"
        probe.mkdir()
        dependency = '    <ProjectReference Include="../app/src/App.Application/App.Application.csproj" />'
        (probe / "Probe.csproj").write_text(PROJECT.replace("    <Compile Include=", dependency + "\n    <Compile Include=", 1))
        (probe / "Program.cs").write_text(program)
        subprocess.run(
            ["dotnet", "run", "--project", str(probe / "Probe.csproj"), "--configuration", "Release"],
            cwd=probe, check=True, timeout=180,
            env={**os.environ, "BF_SMOKE_BROWSER_SCRIPT": str(Path(__file__).with_name("generated-create-real-browser-smoke.cjs"))},
        )


if __name__ == "__main__":
    main()
