using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;

namespace BusinessForge.Cli;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--verify")
        {
            await VerifyC02Async();
            await GenerationPublicationRegression.VerifyAsync();
            Console.WriteLine("BE-07 atomic publication verification passed.");
            await VerifyC06Async();
            Console.WriteLine("Cli C-02/C-06 verification passed.");
            return 0;
        }
        if (args.Length >= 5 && args[0] == "diff")
        {
            return await RunDiffAsync(args[1], args[2], args[3], args[4]);
        }
        if (args.Length == 5 && args[0] == "diff-starter")
            return await StarterRevisionDiff.RunAsync(args[1], args[2], args[3], args[4]);
        if (args.Length >= 5 && args[0] == "apply")
        {
            return await RunApplyAsync(args[1], args[2], args[3], args[4]);
        }
        if (args.Length >= 2 && args[0] == "matrix")
        {
            return await RunMatrixCommandAsync(args[1]);
        }
        Console.WriteLine("BusinessForge.Cli: pass --verify, diff <projectId> <manifestJson> <outputRoot> <planRoot>, diff-starter <projectId> <generatedRoot> <outputRoot> <planRoot>, apply <planRoot> <changeSetId> <expectedBaseDigest> <idempotencyKey>, or matrix <repoRoot>.");
        return 0;
    }

    private static async Task<int> RunDiffAsync(string projectId, string manifestArg, string outputRootArg, string planRootArg)
    {
        var manifestPath = Path.GetFullPath(manifestArg);
        var outputRoot = Path.GetFullPath(outputRootArg);
        var planRoot = Path.GetFullPath(planRootArg);
        if (!File.Exists(manifestPath))
        {
            Console.Error.WriteLine($"Manifest not found: {manifestPath}");
            return 2;
        }

        var bytes = await File.ReadAllBytesAsync(manifestPath);
        if (!TryInspectManifest(bytes, projectId, out var manifestSha, out var entities, out var featureCount, out var error))
        {
            Console.Error.WriteLine(error);
            return 2;
        }

        var opts = new GenerationOptions(projectId, manifestPath, ["backend", "frontend"], outputRoot);
        var diffResult = await GenerationCommands.DiffAsync(
            opts,
            (_, _, _) => Task.FromResult(BuildStagedFiles(projectId, manifestSha, entities, featureCount)),
            planRoot,
            CancellationToken.None);
        if (diffResult.Status != ContractStatus.Success || diffResult.Value is null)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(diffResult.Diagnostics));
            return 2;
        }

        var diff = diffResult.Value;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            changeSetId = diff.ChangeSetId,
            projectId = diff.ProjectId,
            baseDigest = diff.BaseDigest,
            targetDigest = diff.TargetDigest,
            entries = diff.Entries.Select(e => new
            {
                relativePath = e.RelativePath,
                action = e.Action.ToString(),
                oldSha256 = e.OldSha256,
                newSha256 = e.NewSha256,
            }),
        }));
        return 0;
    }

    private static async Task<int> RunApplyAsync(string planRootArg, string changeSetId, string expectedBaseDigest, string idempotencyKey)
    {
        var planRoot = Path.GetFullPath(planRootArg);
        var applyResult = await GenerationCommands.ApplyAsync(planRoot, changeSetId, expectedBaseDigest, idempotencyKey, CancellationToken.None);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            status = applyResult.Status.ToString(),
            changeSetId = applyResult.ChangeSetId,
            exitCode = applyResult.ExitCode,
            conflicts = applyResult.Conflicts,
        }));
        return applyResult.ExitCode;
    }

    private static async Task<int> RunMatrixCommandAsync(string repoRootArg)
    {
        var repoRoot = Path.GetFullPath(repoRootArg);
        var projects = new[] { "crm", "inventory", "hrm" };
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-matrix-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var outputRoot = Path.Combine(tempRoot, "apps");
            var planRoot = Path.Combine(tempRoot, "plans");
            var stageDir = Path.Combine(tempRoot, "stage");
            var pkgDir = Path.Combine(tempRoot, "pkg");
            Directory.CreateDirectory(stageDir);

            var matrix = await ReleaseAcceptance.RunMatrixAsync(
                new string('0', 40),
                projects,
                ["contract"],
                async (proj, profile, ct) =>
                {
                    var manifestPath = Path.Combine(repoRoot, "business", "projects", $"{proj}.json");
                    var bytes = await File.ReadAllBytesAsync(manifestPath, ct);
                    var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
                    var verdicts = new Dictionary<string, GateState>(StringComparer.Ordinal);
                    var planSha = sha;

                    if (TryInspectManifest(bytes, proj, out _, out var entities, out var featureCount, out _))
                    {
                        verdicts["manifestValid"] = GateState.Passed;
                        var opts = new GenerationOptions(proj, manifestPath, ["backend", "frontend"], outputRoot);
                        var diffRes = await GenerationCommands.DiffAsync(
                            opts,
                            (_, _, _) => Task.FromResult(BuildStagedFiles(proj, sha, entities, featureCount)),
                            planRoot,
                            ct);
                        if (diffRes.Status == ContractStatus.Success && diffRes.Value is { } diff)
                        {
                            planSha = diff.TargetDigest;
                            var applyRes = await GenerationCommands.ApplyAsync(planRoot, diff.ChangeSetId, diff.BaseDigest, $"matrix-{proj}", ct);
                            var replayRes = await GenerationCommands.ApplyAsync(planRoot, diff.ChangeSetId, diff.BaseDigest, $"matrix-{proj}", ct);
                            var markerPath = Path.Combine(outputRoot, proj, "Generated", $"{ToPascal(proj)}Manifest.g.cs");
                            var roundtripOk = applyRes.Status == ApplyStatus.Applied
                                && replayRes.Status == ApplyStatus.AlreadyApplied
                                && File.Exists(markerPath);
                            verdicts["diffApply"] = roundtripOk ? GateState.Passed : GateState.Failed;
                            if (roundtripOk)
                            {
                                var projStage = Path.Combine(stageDir, proj);
                                Directory.CreateDirectory(projStage);
                                File.Copy(markerPath, Path.Combine(projStage, $"{ToPascal(proj)}Manifest.g.cs"), overwrite: true);
                            }
                        }
                        else
                        {
                            verdicts["diffApply"] = GateState.Failed;
                        }
                    }
                    else
                    {
                        verdicts["manifestValid"] = GateState.Failed;
                        verdicts["diffApply"] = GateState.NotRun;
                    }

                    return new AcceptanceRowResult(
                        proj, profile, sha, planSha, sha, verdicts,
                        [$"business/projects/{proj}.json", $"generated/{proj}/{ToPascal(proj)}Manifest.g.cs"]);
                },
                CancellationToken.None);

            var pkgRes = await ReleaseAcceptance.PackageAsync(
                matrix,
                "1.0.0-matrix",
                stageDir,
                pkgDir,
                (bundleDir, _) => Task.FromResult(projects.All(p =>
                    File.Exists(Path.Combine(bundleDir, p, $"{ToPascal(p)}Manifest.g.cs")))),
                CancellationToken.None);
            if (pkgRes.Status != ContractStatus.Success || pkgRes.Value is null || !pkgRes.Value.CleanStartPassed)
            {
                matrix = matrix with { EligibleToRelease = false };
            }

            Console.WriteLine(JsonSerializer.Serialize(matrix));
            return matrix.EligibleToRelease ? 0 : 2;
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static bool TryInspectManifest(
        byte[] bytes,
        string expectedProjectId,
        out string sha256,
        out List<string> entityNames,
        out int featureCount,
        out string error)
    {
        sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
        entityNames = [];
        featureCount = 0;
        error = string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(bytes);
            var root = doc.RootElement;
            var project = root.TryGetProperty("project", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
            if (!string.Equals(project, expectedProjectId, StringComparison.Ordinal))
            {
                error = $"Manifest project '{project}' does not match expected '{expectedProjectId}'.";
                return false;
            }
            if (!root.TryGetProperty("entities", out var entities) || entities.ValueKind != JsonValueKind.Array || entities.GetArrayLength() == 0)
            {
                error = "Manifest must declare a non-empty entities array.";
                return false;
            }
            foreach (var entity in entities.EnumerateArray())
            {
                var name = entity.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                if (string.IsNullOrWhiteSpace(name))
                {
                    error = "Every entity must declare a non-empty name.";
                    return false;
                }
                entityNames.Add(name);
            }
            if (root.TryGetProperty("features", out var features) && features.ValueKind == JsonValueKind.Array)
                featureCount = features.GetArrayLength();
            return true;
        }
        catch (JsonException ex)
        {
            error = $"Invalid manifest JSON: {ex.Message}";
            return false;
        }
    }

    private static IReadOnlyDictionary<string, (string Content, bool IsCustom)> BuildStagedFiles(
        string projectId,
        string manifestSha,
        IReadOnlyList<string> entityNames,
        int featureCount)
    {
        var pascal = ToPascal(projectId);
        var files = new Dictionary<string, (string Content, bool IsCustom)>(StringComparer.Ordinal)
        {
            [$"Generated/{pascal}Manifest.g.cs"] = (
                $"// <auto-generated sha256=\"{manifestSha}\" entities=\"{entityNames.Count}\" features=\"{featureCount}\" />\nnamespace {pascal}.Generated;\npublic static class {pascal}ManifestMetadata {{ public const string Sha256 = \"{manifestSha}\"; public const int EntityCount = {entityNames.Count}; public const int FeatureCount = {featureCount}; }}\n",
                false),
            [$"Custom/{pascal}Extensions.cs"] = (
                $"namespace {pascal}.Custom;\npublic static class {pascal}Extensions {{ }}\n",
                true),
        };
        foreach (var entity in entityNames.OrderBy(e => e, StringComparer.Ordinal))
        {
            files[$"Generated/{entity}.g.cs"] = (
                $"// <auto-generated sha256=\"{manifestSha}\" />\nnamespace {pascal}.Generated;\npublic sealed record {entity}Model;\n",
                false);
        }
        return files;
    }

    private static string ToPascal(string value)
    {
        var parts = value.Split(['-', '_', '.'], StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(parts.Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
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
            var commit = sha[..40];
            var partial = await ReleaseAcceptance.RunMatrixAsync(commit, projects, profiles, (proj, prof, _) =>
                Task.FromResult(new AcceptanceRowResult(proj, prof, sha, sha, sha,
                    new Dictionary<string, GateState> { ["manifestValid"] = GateState.Passed, ["diffApply"] = GateState.Passed },
                    [$"{proj}/report.json"])), CancellationToken.None);
            if (partial.EligibleToRelease || partial.Rows.Any(row => row.Verdicts["businessTests"] != GateState.NotRun))
                throw new InvalidOperationException("C-06 must reject missing required gates.");

            var failingMatrix = await ReleaseAcceptance.RunMatrixAsync(commit, projects, profiles, (proj, prof, _) =>
                Task.FromResult(new AcceptanceRowResult(
                    proj, prof, sha, sha, sha,
                    new Dictionary<string, GateState>(ReleaseAcceptance.RequiredVerdicts(GateState.Passed)) { ["businessTests"] = proj == "inventory" ? GateState.Failed : GateState.Passed },
                    [$"{proj}/report.json"])),
                CancellationToken.None);
            if (failingMatrix.EligibleToRelease || !failingMatrix.FailedProjects.SequenceEqual(["inventory"]))
                throw new InvalidOperationException("C-06 single project fail gate check failed.");

            var passingMatrix = await ReleaseAcceptance.RunMatrixAsync(commit, projects, profiles, (proj, prof, _) =>
                Task.FromResult(new AcceptanceRowResult(
                    proj, prof, sha, sha, sha,
                    ReleaseAcceptance.RequiredVerdicts(GateState.Passed),
                    [$"{proj}/report.json"])),
                CancellationToken.None);

            var stageDir = Path.Combine(tempRoot, "stage");
            var pkgDir = Path.Combine(tempRoot, "pkg");
            Directory.CreateDirectory(stageDir);
            await File.WriteAllTextAsync(Path.Combine(stageDir, "demo.bin"), "standalone-bundle");

            var refused = await ReleaseAcceptance.PackageAsync(
                passingMatrix, "1.0.0-rc1", stageDir, pkgDir,
                (_, _) => Task.FromResult(false), CancellationToken.None);
            if (refused.Status != ContractStatus.Rejected || Directory.Exists(pkgDir))
                throw new InvalidOperationException("C-06 failed smoke must not leave a release directory.");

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
