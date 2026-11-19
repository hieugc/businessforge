using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Services;

public class FileUserStoreTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly FileUserStore _store;

    public FileUserStoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        _store = new FileUserStore(_tempRoot);
    }

    [Fact]
    public async Task CreateAndFindUser_ShouldPersistAndRetrieve()
    {
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "alice",
            NormalizedUserName = "ALICE",
            WorkspaceId = Guid.NewGuid(),
            Role = Role.Editor,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true,
            PasswordHash = "hash"
        };

        var result = await _store.CreateAsync(user, default);
        result.Succeeded.Should().BeTrue();

        var fetched = await _store.FindByNameAsync("ALICE", default);
        fetched.Should().NotBeNull();
        fetched!.UserName.Should().Be("alice");
        fetched.Role.Should().Be(Role.Editor);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempRoot, recursive: true); } catch { }
    }
}
