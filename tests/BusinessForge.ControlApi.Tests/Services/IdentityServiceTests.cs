using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Services;

public class IdentityServiceTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly FileUserStore _userStore;
    private readonly FileUserPasswordStore _passwordStore;
    private readonly FileWorkspaceMembershipStore _membershipStore;
    private readonly IdentityService _service;

    private static readonly Guid WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public IdentityServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-id-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        _userStore = new FileUserStore(_tempRoot);
        _passwordStore = new FileUserPasswordStore(_userStore);
        _membershipStore = new FileWorkspaceMembershipStore(_tempRoot);
        _service = new IdentityService(_userStore, _passwordStore, _membershipStore);
    }

    [Fact]
    public async Task LoadUserByIdAsync_WhenUserExists_ReturnsUser()
    {
        var user = new User
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222222").ToString(),
            UserName = "alice",
            NormalizedUserName = "ALICE",
            WorkspaceId = WorkspaceId,
            Role = Role.Editor,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true,
            PasswordHash = "hash"
        };
        await _userStore.CreateAsync(user, default);

        var result = await _service.LoadUserByIdAsync(user.Id, default);

        result.Should().NotBeNull();
        result!.UserName.Should().Be("alice");
        result.WorkspaceId.Should().Be(WorkspaceId);
    }

    [Fact]
    public async Task LoadUserByIdAsync_WhenUserMissing_ReturnsNull()
    {
        var result = await _service.LoadUserByIdAsync("does-not-exist", default);

        result.Should().BeNull();
    }

    [Fact]
    public async Task CreateUserAsync_ValidUser_PersistsAndCreatesMembership()
    {
        var result = await _service.CreateUserAsync(
            "bob", "password123", WorkspaceId, Role.Editor, default);

        result.Result.Succeeded.Should().BeTrue();
        result.User.Should().NotBeNull();
        result.User!.UserName.Should().Be("bob");
        result.User.WorkspaceId.Should().Be(WorkspaceId);
        result.User.Role.Should().Be(Role.Editor);
        result.User.IsActive.Should().BeTrue();
        result.User.PasswordHash.Should().NotBeNull();

        var fetched = await _userStore.FindByNameAsync("BOB", default);
        fetched.Should().NotBeNull();

        var membership = await _membershipStore.GetByUserIdAsync(
            Guid.Parse(fetched!.Id), default);
        membership.Should().NotBeNull();
        membership!.WorkspaceId.Should().Be(WorkspaceId);
        membership.Role.Should().Be(Role.Editor);
    }

    [Fact]
    public async Task CreateUserAsync_DuplicateUsernameWithinWorkspace_Fails()
    {
        await _service.CreateUserAsync("carol", "password123", WorkspaceId, Role.Viewer, default);

        var result = await _service.CreateUserAsync(
            "carol", "another-pass", WorkspaceId, Role.Admin, default);

        result.Result.Succeeded.Should().BeFalse();
        result.User.Should().BeNull();
    }

    [Fact]
    public async Task CreateUserAsync_InvalidUsernamePattern_Fails()
    {
        var result = await _service.CreateUserAsync(
            "bad name!", "password123", WorkspaceId, Role.Viewer, default);

        result.Result.Succeeded.Should().BeFalse();
        result.User.Should().BeNull();
    }

    [Fact]
    public async Task CreateUserAsync_TooShortPassword_Fails()
    {
        var result = await _service.CreateUserAsync(
            "dave", "12345", WorkspaceId, Role.Viewer, default);

        result.Result.Succeeded.Should().BeFalse();
        result.User.Should().BeNull();
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempRoot, recursive: true); } catch { }
    }
}