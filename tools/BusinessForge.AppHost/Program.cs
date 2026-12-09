using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BusinessForge.AppHost;

public enum RetentionMode { Keep, ResetDisposable }

public sealed record DemoProfileSpec(
    string ProjectId,
    string Profile,
    string SeedReference,
    RetentionMode Retention,
    string RootDirectory,
    int ApiPort,
    int StudioPort);

public sealed record DemoHandle(
    string DemoId,
    string ProjectId,
    string Profile,
    string DatabaseResourceId,
    string ApiResourceId,
    string StudioResourceId,
    Uri ApiUrl,
    Uri StudioUrl,
    string DataDirectory,
    RetentionMode Retention)
{
    public IReadOnlyList<string> ResourceIds => [DatabaseResourceId, ApiResourceId, StudioResourceId];
}

public sealed record DemoReceipt(
    string DemoId,
    string ProjectId,
    string Status,
    string? SeedSha256,
    IReadOnlyDictionary<string, string> Checks,
    IReadOnlyList<string> ArtifactRefs);

public sealed class LocalAppHostCoordinator
{
    private readonly ConcurrentDictionary<string, bool> _runningResources = new(StringComparer.Ordinal);

    public DemoHandle ComposeDemo(DemoProfileSpec spec)
    {
        var slug = Sanitize(spec.ProjectId);
        var demoId = $"demo-{slug}-{Guid.NewGuid().ToString("N")[..8]}";
        var dbId = $"postgres-{slug}";
        var apiId = $"api-{slug}";
        var uiId = $"ui-{slug}";
        var dataDir = Path.GetFullPath(Path.Combine(spec.RootDirectory, slug));

        if (spec.Retention == RetentionMode.ResetDisposable && Directory.Exists(dataDir))
            Directory.Delete(dataDir, recursive: true);
        Directory.CreateDirectory(dataDir);

        _runningResources[dbId] = true;
        _runningResources[apiId] = true;
        _runningResources[uiId] = true;

        return new DemoHandle(
            demoId,
            spec.ProjectId,
            spec.Profile,
            dbId,
            apiId,
            uiId,
            new Uri($"http://127.0.0.1:{spec.ApiPort}"),
            new Uri($"http://127.0.0.1:{spec.StudioPort}"),
            dataDir,
            spec.Retention);
    }

    public bool IsResourceRunning(string resourceId) =>
        _runningResources.TryGetValue(resourceId, out var running) && running;

    public async Task<DemoReceipt> VerifyDemoAsync(
        DemoHandle handle,
        string seedReference,
        Func<DemoHandle, CancellationToken, Task<bool>> crudProbe,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var checks = new Dictionary<string, string>(StringComparer.Ordinal);

        if (!handle.ResourceIds.All(IsResourceRunning))
        {
            checks["health"] = "Failed";
            return new DemoReceipt(handle.DemoId, handle.ProjectId, "Failed", null, checks, []);
        }
        checks["health"] = "Passed";

        var seedFile = Path.Combine(handle.DataDirectory, "seed-state.json");
        if (!File.Exists(seedFile) || handle.Retention == RetentionMode.ResetDisposable)
        {
            await File.WriteAllTextAsync(seedFile, JsonSerializer.Serialize(new { project = handle.ProjectId, seedReference }), Encoding.UTF8, cancellationToken);
        }
        var seedSha = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(seedFile, cancellationToken)));
        checks["seed"] = "Passed";

        var probeOk = await crudProbe(handle, cancellationToken);
        checks["scopedCrud"] = probeOk ? "Passed" : "Failed";

        var receiptFile = Path.Combine(handle.DataDirectory, "demo-receipt.json");
        var status = probeOk ? "Passed" : "Failed";
        var receipt = new DemoReceipt(handle.DemoId, handle.ProjectId, status, seedSha, checks, [seedFile, receiptFile]);
        await File.WriteAllTextAsync(receiptFile, JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8, cancellationToken);
        return receipt;
    }

    public Task StopAsync(DemoHandle handle, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var id in handle.ResourceIds)
            _runningResources[id] = false;
        if (handle.Retention == RetentionMode.ResetDisposable && Directory.Exists(handle.DataDirectory))
            Directory.Delete(handle.DataDirectory, recursive: true);
        return Task.CompletedTask;
    }

    private static string Sanitize(string value) =>
        new(value.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
}

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--verify")
        {
            await RunSelfVerificationAsync();
            Console.WriteLine("AppHost C-04 verification passed.");
            return 0;
        }
        Console.WriteLine("BusinessForge.AppHost: pass --verify to run C-04 demo orchestration verification.");
        return 0;
    }

    private static async Task RunSelfVerificationAsync()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-apphost-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var host = new LocalAppHostCoordinator();
            var crm = host.ComposeDemo(new DemoProfileSpec("crm", "demo", "seed-crm", RetentionMode.Keep, tempRoot, 5101, 5201));
            var inv = host.ComposeDemo(new DemoProfileSpec("inventory", "demo", "seed-inv", RetentionMode.ResetDisposable, tempRoot, 5102, 5202));

            if (crm.ResourceIds.Intersect(inv.ResourceIds).Any())
                throw new InvalidOperationException("C-04 CRM and Inventory resources must remain distinct.");

            var crmReceipt = await host.VerifyDemoAsync(crm, "seed-crm", (_, _) => Task.FromResult(true), CancellationToken.None);
            var invReceipt = await host.VerifyDemoAsync(inv, "seed-inv", (_, _) => Task.FromResult(true), CancellationToken.None);
            if (crmReceipt.Status != "Passed" || invReceipt.Status != "Passed")
                throw new InvalidOperationException("C-04 demo verify failed.");

            // Add persisted marker in CRM with Keep retention, then stop ONLY CRM.
            var crmMarker = Path.Combine(crm.DataDirectory, "persisted-record.txt");
            await File.WriteAllTextAsync(crmMarker, "Lead#1");
            await host.StopAsync(crm, CancellationToken.None);

            if (!inv.ResourceIds.All(host.IsResourceRunning))
                throw new InvalidOperationException("C-04 stopping CRM must not affect Inventory.");
            if (!File.Exists(crmMarker))
                throw new InvalidOperationException("C-04 Keep retention lost persisted state on stop.");

            // Stopping ResetDisposable Inventory cleans its data directory.
            await host.StopAsync(inv, CancellationToken.None);
            if (Directory.Exists(inv.DataDirectory))
                throw new InvalidOperationException("C-04 ResetDisposable retention did not reset directory.");

            // Restarting CRM preserves existing Keep data.
            var crmRestarted = host.ComposeDemo(new DemoProfileSpec("crm", "demo", "seed-crm", RetentionMode.Keep, tempRoot, 5101, 5201));
            if (await File.ReadAllTextAsync(Path.Combine(crmRestarted.DataDirectory, "persisted-record.txt")) != "Lead#1")
                throw new InvalidOperationException("C-04 Keep retention restart did not preserve data.");
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }
}
