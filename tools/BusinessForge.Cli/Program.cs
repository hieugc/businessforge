using System.Security.Cryptography;
using System.Text;

namespace BusinessForge.Cli;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--verify")
        {
            await VerifyC02Async();
            await VerifyC06Async();
            Console.WriteLine("Cli C-02/C-06 verification passed.");
            return 0;
        }
        Console.WriteLine("BusinessForge.Cli: pass --verify to run C-02/C-06 verification.");
        return 0;
    }

    private static async Task VerifyC02Async()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-cli-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var outputRoot = Path.Combine(tempRoot, "apps");
            var planRoot = Path.Combine(tempRoot, "plans");
            Directory.CreateDirectory(Path.Combine(outputRoot, "crm", "Custom"));
            Directory.CreateDirectory(Path.Combine(outputRoot, "hrm"));
            var customPath = Path.Combine(outputRoot, "crm", "Custom", "LeadExtension.cs");
            await File.WriteAllTextAsync(customPath, "// initial custom");

            Task<IReadOnlyDictionary<string, (string, bool)>> EmitProject(string project) =>
                Task.FromResult<IReadOnlyDictionary<string, (string, bool)>>(
                    new Dictionary<string, (string, bool)>(StringComparer.Ordinal)
                    {
                        ["Generated/Entity.g.cs"] = ($"// generated for {project}", false),
                        ["Custom/LeadExtension.cs"] = ("// overwritten attempt", true),
                    });

            var crmOpts = new GenerationOptions("crm", "business/projects/crm.json", ["backend", "frontend"], outputRoot);
            var hrmOpts = new GenerationOptions("hrm", "business/projects/hrm.json", ["backend", "frontend"], outputRoot);

            var crmDiff = (await GenerationCommands.DiffAsync(crmOpts, (_, _, _) => EmitProject("crm"), planRoot, CancellationToken.None)).Value!;
            if (await File.ReadAllTextAsync(customPath) != "// initial custom")
                throw new InvalidOperationException("C-02 diff modified live workspace.");

            // Modify custom file between diff and apply -> conflict with zero partial write!
            await File.WriteAllTextAsync(customPath, "// developer modified after diff");
            var conflictApply = await GenerationCommands.ApplyAsync(planRoot, crmDiff.ChangeSetId, crmDiff.BaseDigest, "idem-1", CancellationToken.None);
            if (conflictApply.Status != ApplyStatus.Conflict || conflictApply.ExitCode == 0 || File.Exists(Path.Combine(outputRoot, "crm", "Generated/Entity.g.cs")))
                throw new InvalidOperationException("C-02 conflict/no-partial-write check failed.");

            // Fresh diff + apply + idempotent replay + independent HRM output
            var crmDiff2 = (await GenerationCommands.DiffAsync(crmOpts, (_, _, _) => EmitProject("crm"), planRoot, CancellationToken.None)).Value!;
            var okApply = await GenerationCommands.ApplyAsync(planRoot, crmDiff2.ChangeSetId, crmDiff2.BaseDigest, "idem-2", CancellationToken.None);
            var replay = await GenerationCommands.ApplyAsync(planRoot, crmDiff2.ChangeSetId, crmDiff2.BaseDigest, "idem-2", CancellationToken.None);
            if (okApply.Status != ApplyStatus.Applied || replay.Status != ApplyStatus.AlreadyApplied)
                throw new InvalidOperationException("C-02 apply/idempotency check failed.");

            var hrmDiff = (await GenerationCommands.DiffAsync(hrmOpts, (_, _, _) => EmitProject("hrm"), planRoot, CancellationToken.None)).Value!;
            var hrmApply = await GenerationCommands.ApplyAsync(planRoot, hrmDiff.ChangeSetId, hrmDiff.BaseDigest, "idem-hrm", CancellationToken.None);
            if (hrmApply.Status != ApplyStatus.Applied || await File.ReadAllTextAsync(Path.Combine(outputRoot, "hrm", "Generated/Entity.g.cs")) == await File.ReadAllTextAsync(Path.Combine(outputRoot, "crm", "Generated/Entity.g.cs")))
                throw new InvalidOperationException("C-02 CRM/HRM isolation failed.");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static async Task VerifyC06Async()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-rel-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("candidate")));
            var projects = new[] { "crm", "inventory", "hrm" };
            var profiles = new[] { "smoke" };

            var failingMatrix = await ReleaseAcceptance.RunMatrixAsync(sha, projects, profiles, (proj, prof, _) =>
                Task.FromResult(new AcceptanceRowResult(
                    proj, prof, sha, sha, sha,
                    new Dictionary<string, GateState> { ["unit"] = proj == "inventory" ? GateState.Failed : GateState.Passed },
                    [$"{proj}/report.json"])),
                CancellationToken.None);
            if (failingMatrix.EligibleToRelease || !failingMatrix.FailedProjects.SequenceEqual(["inventory"]))
                throw new InvalidOperationException("C-06 single project fail gate check failed.");

            var passingMatrix = await ReleaseAcceptance.RunMatrixAsync(sha, projects, profiles, (proj, prof, _) =>
                Task.FromResult(new AcceptanceRowResult(
                    proj, prof, sha, sha, sha,
                    new Dictionary<string, GateState> { ["unit"] = GateState.Passed, ["e2e"] = GateState.Passed },
                    [$"{proj}/report.json"])),
                CancellationToken.None);

            var stageDir = Path.Combine(tempRoot, "stage");
            var pkgDir = Path.Combine(tempRoot, "pkg");
            Directory.CreateDirectory(stageDir);
            await File.WriteAllTextAsync(Path.Combine(stageDir, "demo.bin"), "standalone-bundle");

            var packaged = await ReleaseAcceptance.PackageAsync(
                passingMatrix, "1.0.0-rc1", stageDir, pkgDir,
                (bundleDir, _) => Task.FromResult(File.Exists(Path.Combine(bundleDir, "demo.bin"))),
                CancellationToken.None);
            if (packaged.Status != Application.Abstractions.ContractStatus.Success || !packaged.Value!.CleanStartPassed)
                throw new InvalidOperationException("C-06 clean-package release verification failed.");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
