#!/usr/bin/env python3
"""Generate the opted-in CRM Lead fixture and run Browser → Kestrel → disposable PostgreSQL."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tests/Integration"))
from generated_crm_lead_crud_smoke import CS, PROGRAM, build_fixture, generate

DRIVER = r"""
using var browser = new System.Diagnostics.Process();
browser.StartInfo.FileName = "node";
browser.StartInfo.ArgumentList.Add(Environment.GetEnvironmentVariable("BF_SMOKE_BROWSER_SCRIPT")!);
browser.StartInfo.ArgumentList.Add(Path.GetFullPath("../app/frontend"));
browser.StartInfo.Environment["BF_SMOKE_API_URL"] = app.Urls.Single();
if (!browser.Start()) throw new InvalidOperationException("Could not start Chromium journey.");
using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(100));
try { await browser.WaitForExitAsync(deadline.Token); }
catch (OperationCanceledException)
{
    browser.Kill(entireProcessTree: true);
    throw;
}
Check(browser.ExitCode == 0, "CRM Chromium journey failed");
await using (var db = new CrmDbContext(options))
{
    var lead = await db.Set<CrmLead>().AsNoTracking().SingleAsync();
    Check(lead.Name == "Browser authorized lead" && lead.Source == "Website" &&
        lead.Amount == 9999999999999999.99m && lead.Status == CrmLeadStatus.New && lead.OwnerId == null,
        "Expected just one authorized row with exact decimal and server-owned defaults");
}
Console.WriteLine("PASS: PostgreSQL has exactly one authorized Lead; decimal(18,2), New, and no owner verified.");
"""


def program():
    program = "using Microsoft.AspNetCore.Hosting;\nusing Microsoft.AspNetCore.DataProtection;\n" + PROGRAM.replace(
        "builder.WebHost.UseTestServer();", 'builder.WebHost.UseUrls("http://127.0.0.1:0");')
    program = program.replace('new PostgreSqlBuilder("postgres:17-alpine").Build()',
                              'new PostgreSqlBuilder("postgres:17-alpine").WithPassword(Guid.NewGuid().ToString("N")).Build()')
    program = program.replace("builder.Services.AddAuthorization();", "builder.Services.AddAuthorization();\n"
                              "builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();")
    remove_from = program.index("using var client = app.GetTestClient();")
    retain_from = program.index("sealed record ProbeScope", remove_from)
    program = program[:remove_from] + DRIVER + program[retain_from:]
    return program.replace(
        'if (!Request.Headers.TryGetValue("X-Test-Auth", out var header)) return Task.FromResult(AuthenticateResult.NoResult());\n'
        '        var actor = header.ToString();',
        'var authorization = Request.Headers.Authorization.ToString();\n'
        '        var actor = authorization.StartsWith("Bearer ", StringComparison.Ordinal) ? authorization[7..] : "";\n'
        '        if (actor is not ("Viewer" or "Editor")) return Task.FromResult(AuthenticateResult.NoResult());',
    )


def main():
    with tempfile.TemporaryDirectory(prefix="bf-crm-create-journey-") as directory:
        root = Path(directory).resolve()
        manifest = root / "crm.json"
        manifest.write_text(json.dumps(build_fixture()))
        source = generate(manifest, root / "app")
        studio = Path(os.environ.get("BF_SMOKE_STUDIO_MODULES", ROOT / "src/BusinessForge.Studio/node_modules"))
        # Reuse local pinned toolchain for a real compile; mutate only the disposable generated app.
        (source / "frontend/node_modules").symlink_to(studio.resolve(strict=True), target_is_directory=True)
        subprocess.run(["node", str(studio / "typescript/bin/tsc"), "--noEmit"],
                       cwd=source / "frontend", check=True, timeout=45)
        probe = root / "probe"
        probe.mkdir()
        (probe / "Probe.csproj").write_text(CS)
        (probe / "Program.cs").write_text(program())
        subprocess.run(["dotnet", "run", "-c", "Release", "--project", "Probe.csproj"], cwd=probe,
                       env=dict(os.environ, MSBUILDDISABLENODEREUSE="1",
                                BF_SMOKE_BROWSER_SCRIPT=str(Path(__file__).resolve().with_name("generated-crm-create-browser.cjs"))),
                       check=True, timeout=180)


if __name__ == "__main__":
    main()
