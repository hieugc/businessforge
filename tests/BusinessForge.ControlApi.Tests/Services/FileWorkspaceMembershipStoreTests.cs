using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Services;

public class FileWorkspaceMembershipStoreTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly FileWorkspaceMembershipStore _store;

    public FileWorkspaceMembershipStoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-ws-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        _store = new FileWorkspaceMembershipStore(_tempRoot);
    }

    [Fact]
    public async Task AddAsync_And_GetByUserIdAsync_ShouldRoundTrip()
    {
        var userId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var membership = new WorkspaceMembership
        {
            UserId = userId,
            WorkspaceId = workspaceId,
            Role = Role.Editor,
            JoinedAt = DateTimeOffset.UtcNow
        };

        var addResult = await _store.AddAsync(membership, default);
        addResult.Succeeded.Should().BeTrue();

        var fetched = await _store.GetByUserIdAsync(userId, default);
        fetched.Should().NotBeNull();
        fetched!.UserId.Should().Be(userId);
        fetched.WorkspaceId.Should().Be(workspaceId);
        fetched.Role.Should().Be(Role.Editor);
    }

    [Fact]
    public async Task GetByUserIdAsync_WhenMissing_ShouldReturnNull()
    {
        var fetched = await _store.GetByUserIdAsync(Guid.Parse("33333333-3333-3333-3333-333333333333"), default);
        fetched.Should().BeNull();
    }

    [Fact]
    public async Task GetByWorkspaceIdAsync_ShouldReturnAllMembers()
    {
        var ws = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var u1 = Guid.Parse("55555555-5555-5555-5555-555555555555");
        var u2 = Guid.Parse("66666666-6666-6666-6666-666666666666");

        await _store.AddAsync(new WorkspaceMembership { UserId = u1, WorkspaceId = ws, Role = Role.Viewer, JoinedAt = DateTimeOffset.UtcNow }, default);
        await _store.AddAsync(new WorkspaceMembership { UserId = u2, WorkspaceId = ws, Role = Role.Editor, JoinedAt = DateTimeOffset.UtcNow }, default);

        var members = await _store.GetByWorkspaceIdAsync(ws, default);
        members.Should().HaveCount(2);
        members.Select(m => m.UserId).Should().Contain(u1).And.Contain(u2);
    }

    [Fact]
    public async Task SetActiveAsync_DeactivatesMembership()
    {
        var userId = Guid.Parse("77777777-7777-7777-7777-777777777777");
        var ws = Guid.Parse("88888888-8888-8888-8888-888888888888");

        await _store.AddAsync(new WorkspaceMembership { UserId = userId, WorkspaceId = ws, Role = Role.Admin, JoinedAt = DateTimeOffset.UtcNow }, default);

        var deactivateResult = await _store.SetActiveAsync(userId, false, default);
        deactivateResult.Succeeded.Should().BeTrue();

        var fetched = await _store.GetByUserIdAsync(userId, default);
        fetched!.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task AddAsync_DuplicateUserId_ShouldFail()
    {
        var userId = Guid.Parse("99999999-9999-9999-9999-999999999999");
        var ws = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        var first = new WorkspaceMembership { UserId = userId, WorkspaceId = ws, Role = Role.Viewer, JoinedAt = DateTimeOffset.UtcNow };
        await _store.AddAsync(first, default);

        var duplicate = new WorkspaceMembership { UserId = userId, WorkspaceId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), Role = Role.Editor, JoinedAt = DateTimeOffset.UtcNow };
        var result = await _store.AddAsync(duplicate, default);

        result.Succeeded.Should().BeFalse();
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempRoot, recursive: true); } catch { }
    }
}