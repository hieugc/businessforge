using System.Diagnostics;
using System.Text.RegularExpressions;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.GeneratedApp.E2E;

public sealed record JourneyStepOutcome(bool Passed, string? Actual, string? CapturedDiagnostic = null);

public sealed class IsolatedJourneyFixture : IJourneyFixture
{
    private readonly Uri _baseUri;
    private readonly Func<RevisionIdentity, Guid, CancellationToken, Task>? _resetHook;

    public IsolatedJourneyFixture(Uri baseUri, Func<RevisionIdentity, Guid, CancellationToken, Task>? resetHook = null)
    {
        _baseUri = baseUri ?? throw new ArgumentNullException(nameof(baseUri));
        _resetHook = resetHook;
    }

    public async Task<ContractResult<JourneySession>> ResetAsync(
        RevisionIdentity project, Guid testRunId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (project.Project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(project.Project.ProjectId))
        {
            return new ContractResult<JourneySession>(
                ContractStatus.Forbidden, null, [new("FORBIDDEN", "Invalid workspace project scope for E2E fixture.")]);
        }
        if (testRunId == Guid.Empty)
        {
            return new ContractResult<JourneySession>(
                ContractStatus.Rejected, null, [new("INVALID_TEST_RUN", "TestRunId must be non-empty.")]);
        }
        if (_resetHook is not null)
            await _resetHook(project, testRunId, cancellationToken);

        var workspaceRef = $"isolated-{project.Project.ProjectId}-{testRunId:N}";
        var session = new JourneySession(testRunId, project, _baseUri, workspaceRef);
        return new ContractResult<JourneySession>(ContractStatus.Success, session, []);
    }
}

public sealed partial class IsolatedJourneyRunner : IJourneyRunner
{
    private readonly string _artifactRoot;
    private readonly Func<BrowserJourney, JourneySession, JourneyStep, CancellationToken, Task<JourneyStepOutcome>> _stepExecutor;

    public IsolatedJourneyRunner(
        string artifactRoot,
        Func<BrowserJourney, JourneySession, JourneyStep, CancellationToken, Task<JourneyStepOutcome>> stepExecutor)
    {
        _artifactRoot = Path.GetFullPath(artifactRoot);
        _stepExecutor = stepExecutor ?? throw new ArgumentNullException(nameof(stepExecutor));
    }

    public async Task<JourneyResult> RunAsync(
        BrowserJourney journey, JourneySession session, CancellationToken cancellationToken)
    {
        if (journey.FixtureRevision != session.Revision.ManifestSha256)
        {
            return new JourneyResult(
                journey.Id, SuiteStatus.Failed,
                [new JourneyStepResult("revision-check", SuiteStatus.Failed, session.Revision.ManifestSha256, journey.FixtureRevision, TimeSpan.Zero)],
                null);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(journey.Timeout > TimeSpan.Zero ? journey.Timeout : TimeSpan.FromSeconds(30));

        var results = new List<JourneyStepResult>(journey.Steps.Count);
        var diagnostics = new List<string>();
        var overallStatus = SuiteStatus.Passed;

        foreach (var step in journey.Steps)
        {
            var sw = Stopwatch.StartNew();
            if (timeoutCts.IsCancellationRequested)
            {
                overallStatus = cancellationToken.IsCancellationRequested ? SuiteStatus.Cancelled : SuiteStatus.TimedOut;
                results.Add(new JourneyStepResult(step.Id, overallStatus, step.Expected, "Execution stopped before step", sw.Elapsed));
                break;
            }

            if (!Enum.IsDefined(step.Action))
            {
                overallStatus = SuiteStatus.Failed;
                results.Add(new JourneyStepResult(step.Id, SuiteStatus.Failed, step.Expected, "Disallowed journey action", sw.Elapsed));
                diagnostics.Add($"step={step.Id} blocked disallowed action");
                break;
            }

            var outcome = await _stepExecutor(journey, session, step, timeoutCts.Token);
            sw.Stop();
            var status = outcome.Passed ? SuiteStatus.Passed : SuiteStatus.Failed;
            results.Add(new JourneyStepResult(step.Id, status, step.Expected, outcome.Actual, sw.Elapsed));
            if (!outcome.Passed)
            {
                overallStatus = SuiteStatus.Failed;
                diagnostics.Add($"step={step.Id} expected={step.Expected} actual={outcome.Actual} diag={outcome.CapturedDiagnostic}");
                break;
            }
        }

        string? artifactRef = null;
        if (overallStatus != SuiteStatus.Passed)
        {
            Directory.CreateDirectory(_artifactRoot);
            var fileName = $"{session.TestRunId:N}-{SanitizeFileName(journey.Id)}.log";
            var fullPath = Path.Combine(_artifactRoot, fileName);
            await File.WriteAllTextAsync(fullPath, RedactSecrets(string.Join('\n', diagnostics)), CancellationToken.None);
            artifactRef = fullPath;
        }

        return new JourneyResult(journey.Id, overallStatus, results, artifactRef);
    }

    public static string RedactSecrets(string raw)
    {
        var redacted = BearerRegex().Replace(raw, "Bearer [REDACTED]");
        redacted = PasswordJsonRegex().Replace(redacted, "\"$1\": \"[REDACTED]\"");
        redacted = PasswordKvRegex().Replace(redacted, "$1=[REDACTED]");
        return redacted;
    }

    private static string SanitizeFileName(string name) =>
        new(name.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray());

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerRegex();

    [GeneratedRegex(@"""(password|secret|token|authorization|cookie)""\s*:\s*""[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex PasswordJsonRegex();

    [GeneratedRegex(@"\b(password|secret|token)\s*=\s*[^\s;,&]+", RegexOptions.IgnoreCase)]
    private static partial Regex PasswordKvRegex();
}
