using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Services;

public class FileUserPasswordStoreTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly FileUserStore _userStore;
    private readonly FileUserPasswordStore _passwordStore;

    public FileUserPasswordStoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-pw-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        _userStore = new FileUserStore(_tempRoot);
        _passwordStore = new FileUserPasswordStore(_userStore);
    }

    [Fact]
    public async Task VerifyHashedPassword_ShouldReturnSuccess_WhenPasswordMatches()
    {
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "alice",
            NormalizedUserName = "ALICE",
            WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Role = Role.Editor,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true
        };

        user.PasswordHash = _passwordStore.HashPassword("correct-horse-battery-staple");

        var result = _passwordStore.VerifyHashedPassword(user, "correct-horse-battery-staple");

        result.Should().Be(PasswordVerificationResult.Success);
    }

    [Fact]
    public async Task VerifyHashedPassword_ShouldReturnFailure_WhenPasswordIsWrong()
    {
        var user = new User
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222222").ToString() + "-2",
            UserName = "bob",
            NormalizedUserName = "BOB",
            WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Role = Role.Viewer,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true
        };

        user.PasswordHash = _passwordStore.HashPassword("correct-horse-battery-staple");

        var result = _passwordStore.VerifyHashedPassword(user, "wrong-password");

        result.Should().Be(PasswordVerificationResult.Failed);
    }

    [Fact]
    public async Task VerifyHashedPassword_ShouldReturnFailure_WhenHashIsNotRecoverable()
    {
        var user = new User
        {
            Id = "not-a-real-hash-user",
            UserName = "carol",
            NormalizedUserName = "CAROL",
            WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Role = Role.Viewer,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true,
            PasswordHash = "not-a-valid-identity-hash"
        };

        var result = _passwordStore.VerifyHashedPassword(user, "any-password");

        result.Should().Be(PasswordVerificationResult.Failed);
    }

    [Fact]
    public async Task HashPassword_ShouldProduceDifferentHashes_WhenCalledTwice()
    {
        var hash1 = _passwordStore.HashPassword("password123");
        var hash2 = _passwordStore.HashPassword("password123");

        hash1.Should().NotBeEquivalentTo(hash2);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempRoot, recursive: true); } catch { }
    }
}