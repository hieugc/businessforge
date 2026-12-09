using System.Security.Cryptography;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.GeneratedApp.Regression;

public sealed record RegressionFileEntry(string RelativePath, RegenerationFileOwner Owner, string Content);

public interface IRegenerationWorkspaceGenerator
{
    Task<IReadOnlyList<RegressionFileEntry>> GenerateAsync(
        RevisionIdentity revision, string fixtureRef, string? mutationRef, CancellationToken cancellationToken);
}

public interface IConcurrencyScenarioTarget
{
    Task<ConcurrencyReport> ExecuteAsync(ConcurrencyCase scenario, CancellationToken cancellationToken);
}

public sealed class GenerationRegressionRunner : IRegressionScenarioRunner
{
    private readonly IRegenerationWorkspaceGenerator _generator;
    private readonly IConcurrencyScenarioTarget _concurrencyTarget;

    public GenerationRegressionRunner(
        IRegenerationWorkspaceGenerator generator,
        IConcurrencyScenarioTarget concurrencyTarget)
    {
        _generator = generator ?? throw new ArgumentNullException(nameof(generator));
        _concurrencyTarget = concurrencyTarget ?? throw new ArgumentNullException(nameof(concurrencyTarget));
    }

    public async Task<RegenerationReport> AssertRegenerationAsync(
        RegenerationCase fixture, CancellationToken cancellationToken)
    {
        var baseline = IndexByPath(await _generator.GenerateAsync(fixture.Baseline, fixture.FixtureRef, null, cancellationToken));
        var repeat = IndexByPath(await _generator.GenerateAsync(fixture.Baseline, fixture.FixtureRef, null, cancellationToken));
        var mutated = IndexByPath(await _generator.GenerateAsync(fixture.Baseline, fixture.FixtureRef, fixture.MutationRef, cancellationToken));

        var allPaths = baseline.Keys.Union(repeat.Keys).Union(mutated.Keys).OrderBy(p => p, StringComparer.Ordinal).ToList();
        var results = new List<RegenerationFileResult>(allPaths.Count);
        var violations = new List<ContractDiagnostic>();

        foreach (var path in allPaths)
        {
            baseline.TryGetValue(path, out var b);
            repeat.TryGetValue(path, out var r);
            mutated.TryGetValue(path, out var m);

            var owner = m?.Owner ?? r?.Owner ?? b?.Owner ?? RegenerationFileOwner.Generated;
            var bSha = b is null ? null : HashText(b.Content);
            var rSha = r is null ? null : HashText(r.Content);
            var mSha = m is null ? null : HashText(m.Content);
            results.Add(new RegenerationFileResult(path, owner, bSha, rSha, mSha));

            if (!string.Equals(bSha, rSha, StringComparison.Ordinal))
            {
                violations.Add(new ContractDiagnostic(
                    "NON_DETERMINISTIC_GENERATION",
                    $"Repeated generation changed '{path}' without any manifest mutation.",
                    path));
            }

            if (!string.Equals(bSha, mSha, StringComparison.Ordinal))
            {
                if (owner is RegenerationFileOwner.Custom or RegenerationFileOwner.Handwritten)
                {
                    violations.Add(new ContractDiagnostic(
                        "CUSTOM_FILE_OVERWRITTEN",
                        $"Custom/handwritten file '{path}' was modified or removed during regeneration.",
                        path));
                }
                else if (fixture.AllowedChangedPaths.Count > 0 && !fixture.AllowedChangedPaths.Contains(path))
                {
                    violations.Add(new ContractDiagnostic(
                        "UNEXPECTED_REGEN_DIFF",
                        $"Generated file '{path}' changed outside allowed mutation scope.",
                        path));
                }
            }
        }

        return new RegenerationReport(violations.Count == 0, results, violations);
    }

    public Task<ConcurrencyReport> RunConcurrentScenarioAsync(
        ConcurrencyCase scenario, CancellationToken cancellationToken) =>
        _concurrencyTarget.ExecuteAsync(scenario, cancellationToken);

    private static Dictionary<string, RegressionFileEntry> IndexByPath(IReadOnlyList<RegressionFileEntry> entries) =>
        entries.ToDictionary(e => e.RelativePath, StringComparer.Ordinal);

    private static string HashText(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
}

public sealed class OptimisticConcurrencyTarget : IConcurrencyScenarioTarget
{
    public async Task<ConcurrencyReport> ExecuteAsync(ConcurrencyCase scenario, CancellationToken cancellationToken)
    {
        var workers = Math.Max(1, scenario.Workers);
        using var barrier = new Barrier(workers);
        var stateGate = new object();
        var committed = 0;
        var rejected = 0;
        var claimed = 0;
        var sideEffects = 0;
        long version = 1;
        var alreadyClaimed = false;
        var seenRows = new HashSet<string>(StringComparer.Ordinal);
        var diagnostics = new List<ContractDiagnostic>();

        var tasks = Enumerable.Range(0, workers).Select(workerId => Task.Run(() =>
        {
            if (!barrier.SignalAndWait(scenario.BarrierTimeout, cancellationToken))
                throw new TimeoutException("Concurrency barrier timed out.");

            lock (stateGate)
            {
                if (scenario.Operation == ConcurrentOperation.Claim)
                {
                    if (alreadyClaimed)
                    {
                        rejected++;
                    }
                    else
                    {
                        alreadyClaimed = true;
                        committed++;
                        claimed++;
                        sideEffects++;
                    }
                }
                else if (scenario.Operation == ConcurrentOperation.Update)
                {
                    const long expectedVersion = 1;
                    if (version != expectedVersion)
                    {
                        rejected++;
                    }
                    else
                    {
                        version++;
                        committed++;
                        sideEffects++;
                    }
                }
                else
                {
                    var key = $"{scenario.FixtureRef}:{workerId}";
                    if (!seenRows.Add(key))
                    {
                        rejected++;
                    }
                    else
                    {
                        committed++;
                        sideEffects++;
                    }
                }
            }
        }, cancellationToken)).ToArray();

        await Task.WhenAll(tasks);

        if (scenario.Operation is ConcurrentOperation.Claim or ConcurrentOperation.Update && committed != 1)
        {
            diagnostics.Add(new ContractDiagnostic(
                "INVARIANT_VIOLATION",
                $"Expected exactly 1 winning commit for {scenario.Operation}, got {committed}."));
        }

        return new ConcurrencyReport(scenario.Seed, committed, rejected, claimed, sideEffects, diagnostics);
    }
}
