using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.Infrastructure.Persistence.Testing;

public sealed class FileAcceptanceCaseStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bf-case-" + Guid.NewGuid().ToString("N"));
    private readonly WorkspaceProject _project = new(Guid.NewGuid(), "crm");
    private readonly Guid _revisionId = Guid.NewGuid();
    private static readonly string ManifestDigest = new('a', 64);
    private static readonly string IrDigest = new('b', 64);

    [Fact]
    public async Task SavesCanonicalBytesAndAllowsOnlyIdenticalReplayForRevision()
    {
        var identity = Identity();
        var store = Store(Pin(identity));
        var firstDraft = Draft with { Given = Json("""{"z":[2,1],"a":{"right":2,"left":1}}""") };
        var first = await store.SaveAsync(firstDraft, identity, default);
        Assert.Equal(ContractStatus.Success, first.Status);
        Assert.Equal(1, first.Value!.Version);
        Assert.Equal(IrDigest, first.Value.IrDigest);
        Assert.Equal(ManifestDigest, first.Value.Revision.ManifestSha256);
        var file = Assert.Single(Directory.GetFiles(_root, "*.json", SearchOption.AllDirectories));
        var contents = await File.ReadAllTextAsync(file);
        Assert.Contains("\"given\":{\"a\":{\"left\":1,\"right\":2},\"z\":[2,1]}", contents);

        var restart = Store(Pin(identity));
        var reordered = firstDraft with
        {
            Given = Json("""{"a":{"left":1,"right":2},"z":[2,1]}"""),
            FixtureRefs = firstDraft.FixtureRefs.Reverse().ToArray()
        };
        Assert.Equal(ContractStatus.Success, (await restart.SaveAsync(reordered, identity, default)).Status);
        Assert.Equal(ContractStatus.Conflict, (await restart.SaveAsync(
            reordered with { Expected = Json("""{"LEAD_AMOUNT_MIN":null}""") }, identity, default)).Status);
        Assert.Equal(contents, await File.ReadAllTextAsync(file));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task WrongWorkspaceMissingPinAndDigestMismatchNeverWrite()
    {
        var identity = Identity();
        var resolver = new ExactResolver(Pin(identity));
        var store = new FileAcceptanceCaseStore(_root, _project.WorkspaceId, resolver);
        var other = identity with { Project = _project with { WorkspaceId = Guid.NewGuid() } };
        Assert.Equal(ContractStatus.Forbidden, (await store.SaveAsync(Draft, other, default)).Status);
        Assert.Equal(0, resolver.Calls);
        Assert.Equal(ContractStatus.NotFound, (await store.SaveAsync(
            Draft, identity with { RevisionId = Guid.NewGuid() }, default)).Status);
        Assert.Equal(ContractStatus.Conflict, (await store.SaveAsync(
            Draft, identity with { ManifestSha256 = new('c', 64) }, default)).Status);
        Assert.Equal(ContractStatus.Rejected, (await store.SaveAsync(
            Draft with { CaseId = "../crm" }, identity, default)).Status);
        Assert.Equal("INVALID_CASE_JSON", Assert.Single((await store.SaveAsync(
            Draft with { Given = Json("""{"x":1,"x":2}""") }, identity, default)).Diagnostics).Code);
        Assert.False(Directory.Exists(_root));

        var otherStore = new FileAcceptanceCaseStore(_root, other.Project.WorkspaceId, new ExactResolver(Pin(other)));
        Assert.Equal(ContractStatus.Success, (await otherStore.SaveAsync(Draft, other, default)).Status);
        Assert.Equal(ContractStatus.Success, (await store.SaveAsync(Draft, identity, default)).Status);
        Assert.Equal(2, Directory.GetFiles(_root, "*.json", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task ConcurrentDifferentWritersProduceOneConflictAndOneCompleteFile()
    {
        var identity = Identity();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = Store(Pin(identity));
        var second = Store(Pin(identity));
        async Task<ContractResult<VersionedAcceptanceCase>> Write(FileAcceptanceCaseStore store, int amount)
        {
            await ready.Task;
            return await store.SaveAsync(Draft with { Input = Json($$"""{"lead-amount":{{amount}}}""") }, identity, default);
        }

        var writes = new[] { Write(first, 1), Write(second, 2) };
        ready.SetResult();
        var outcomes = await Task.WhenAll(writes);
        var winner = Assert.Single(outcomes, result => result.Status == ContractStatus.Success);
        Assert.Single(outcomes, result => result.Status == ContractStatus.Conflict);
        var file = Assert.Single(Directory.GetFiles(_root, "*.json", SearchOption.AllDirectories));
        using var stored = JsonDocument.Parse(await File.ReadAllTextAsync(file));
        Assert.Equal(winner.Value!.Draft.Input.GetProperty("lead-amount").GetInt32(),
            stored.RootElement.GetProperty("draft").GetProperty("input").GetProperty("lead-amount").GetInt32());
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task RejectsUnverifiedResolverOutputAndHonorsCancellationWithoutPublishing()
    {
        var identity = Identity();
        var wrongScope = identity with { Project = _project with { ProjectId = "other-project" } };
        var store = new FileAcceptanceCaseStore(_root, _project.WorkspaceId,
            new UncheckedResolver(Pin(wrongScope)));
        var result = await store.SaveAsync(Draft, identity, default);
        Assert.Equal(ContractStatus.Unavailable, result.Status);
        Assert.Equal("CASE_REVISION_UNVERIFIED", Assert.Single(result.Diagnostics).Code);

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Store(Pin(identity)).SaveAsync(Draft, identity, cancelled.Token));
        Assert.False(Directory.Exists(_root));
    }

    private sealed class UncheckedResolver(AcceptanceRevisionPin pin) : IAcceptanceRevisionResolver
    {
        public Task<AcceptanceRevisionPin?> FindAsync(
            WorkspaceProject project, Guid revisionId, CancellationToken cancellationToken) =>
            Task.FromResult<AcceptanceRevisionPin?>(pin);
    }

    private RevisionIdentity Identity() => new(_project, _revisionId, ManifestDigest);
    private static AcceptanceRevisionPin Pin(RevisionIdentity identity) => new(identity, IrDigest);
    private FileAcceptanceCaseStore Store(AcceptanceRevisionPin pin) =>
        new(_root, _project.WorkspaceId, new ExactResolver(pin));

    private static ScenarioDraft Draft => new("lead-amount-case", "CRM.LEADS.ASSIGN", ["LEAD_AMOUNT_MIN"],
        Json("{}"), Json("""{"lead-amount":-1}"""), Json("""{"LEAD_AMOUNT_MIN":"AMOUNT_MIN"}"""),
        ["fixture-b", "fixture-a"], "fixture-only");

    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private sealed class ExactResolver(AcceptanceRevisionPin pin) : IAcceptanceRevisionResolver
    {
        public int Calls { get; private set; }

        public Task<AcceptanceRevisionPin?> FindAsync(
            WorkspaceProject project, Guid revisionId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return Task.FromResult<AcceptanceRevisionPin?>(
                project == pin.Revision.Project && revisionId == pin.Revision.RevisionId ? pin : null);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
