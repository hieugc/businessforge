using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Authentication.Integration;

public sealed class BootstrapSeederTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly List<IDisposable> _disposables = new();

    public BootstrapSeederTests()
    {
        _tempRoot = Path.Combine(
            Path.GetTempPath(),
            "bf-bootstrap-tests-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();

        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    private WebApplicationFactory<Program> BuildFactory(
        Dictionary<string, string> bootstrapConfig)
    {
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);
        Environment.SetEnvironmentVariable(
            "JWT_SECRET",
            "test-secret-key-which-is-at-least-32-chars!!!");

        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((ctx, config) =>
                {
                    config.AddInMemoryCollection(bootstrapConfig);
                });

                // Explicitly override options after normal configuration binding.
                // This prevents shell environment variables from leaking into tests.
                builder.ConfigureTestServices(services =>
                {
                    services.PostConfigure<BootstrapAdminOptions>(options =>
                    {
                        options.Username =
                            bootstrapConfig.GetValueOrDefault(
                                "BootstrapAdmin:Username") ?? string.Empty;

                        options.Password =
                            bootstrapConfig.GetValueOrDefault(
                                "BootstrapAdmin:Password") ?? string.Empty;

                        options.WorkspaceName =
                            bootstrapConfig.GetValueOrDefault(
                                "BootstrapAdmin:WorkspaceName") ?? string.Empty;

                        options.WorkspaceId =
                            bootstrapConfig.GetValueOrDefault(
                                "BootstrapAdmin:WorkspaceId");
                    });
                });
            });

        _disposables.Add(factory);
        return factory;
    }

    [Fact]
    public async Task Seeding_CreatesAdminUserAndWorkspace()
    {
        var factory = BuildFactory(new Dictionary<string, string>
        {
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "AdminWorkspace",
        });

        var client = factory.CreateClient();

        var userStore = factory.Services.GetRequiredService<FileUserStore>();
        var admin = await userStore.FindByNameAsync(
            "admin",
            CancellationToken.None);

        Assert.NotNull(admin);
        Assert.Equal(Role.Admin, admin.Role);
        Assert.NotEqual(Guid.Empty, admin.WorkspaceId);

        var workspaceDir = Path.Combine(
            _tempRoot,
            ".businessforge",
            "workspaces",
            admin.WorkspaceId.ToString("D"));

        Assert.True(Directory.Exists(workspaceDir));

        var metaPath = Path.Combine(workspaceDir, "workspace.json");
        Assert.True(File.Exists(metaPath));

        var metaJson = await File.ReadAllTextAsync(metaPath);
        var meta = JsonSerializer.Deserialize<WorkspaceMeta>(metaJson);

        Assert.NotNull(meta);
        Assert.Equal(admin.WorkspaceId, meta.id);
        Assert.Equal("AdminWorkspace", meta.name);
        Assert.True(meta.created_at.Year >= 2020);
    }

    [Fact]
    public async Task Seeding_IsIdempotent_WhenAdminAlreadyExists()
    {
        var factory = BuildFactory(new Dictionary<string, string>
        {
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "AdminWorkspace",
        });

        var client = factory.CreateClient();

        var userStore = factory.Services.GetRequiredService<FileUserStore>();
        var firstRun = await userStore.FindByNameAsync(
            "admin",
            CancellationToken.None);

        Assert.NotNull(firstRun);

        await BootstrapSeeder.SeedBootstrapAdminAsync(factory.Services);

        var secondRun = await userStore.FindByNameAsync(
            "admin",
            CancellationToken.None);

        Assert.NotNull(secondRun);
        Assert.Equal(firstRun.Id, secondRun.Id);

        var identityDir = Path.Combine(
            _tempRoot,
            ".businessforge",
            "identity");

        var usersPath = Path.Combine(identityDir, "users.json");

        var usersText = await File.ReadAllTextAsync(
            usersPath,
            CancellationToken.None);

        using var usersDocument = JsonDocument.Parse(usersText);
        var usersArray = usersDocument.RootElement;

        Assert.Equal(JsonValueKind.Array, usersArray.ValueKind);

        var adminCount = 0;

        foreach (var user in usersArray.EnumerateArray())
        {
            var userName = user.GetProperty("userName").GetString();

            if (string.Equals(
                userName,
                "admin",
                StringComparison.OrdinalIgnoreCase))
            {
                adminCount++;
            }
        }

        Assert.Equal(1, adminCount);
    }

    [Fact]
    public async Task Seeding_UsesExplicitWorkspaceId_WhenConfigured()
    {
        var explicitId = Guid.NewGuid();

        var factory = BuildFactory(new Dictionary<string, string>
        {
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "AdminWorkspace",
            ["BootstrapAdmin:WorkspaceId"] = explicitId.ToString("D"),
        });

        var client = factory.CreateClient();

        var userStore = factory.Services.GetRequiredService<FileUserStore>();
        var admin = await userStore.FindByNameAsync(
            "admin",
            CancellationToken.None);

        Assert.NotNull(admin);
        Assert.Equal(explicitId, admin.WorkspaceId);

        var workspaceDir = Path.Combine(
            _tempRoot,
            ".businessforge",
            "workspaces",
            explicitId.ToString("D"));

        Assert.True(Directory.Exists(workspaceDir));

        var metaPath = Path.Combine(workspaceDir, "workspace.json");
        Assert.True(File.Exists(metaPath));

        var meta = JsonSerializer.Deserialize<WorkspaceMeta>(
            await File.ReadAllTextAsync(metaPath));

        Assert.NotNull(meta);
        Assert.Equal(explicitId, meta.id);
    }

    [Fact]
    public void Seeding_FailsFast_WhenBootstrapConfigIncomplete()
    {
        var factory = BuildFactory(new Dictionary<string, string>());

        var exception = Assert.Throws<InvalidOperationException>(
            () => factory.CreateClient());

        Assert.Contains(
            "BootstrapAdmin",
            exception.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    private sealed record WorkspaceMeta(
        Guid id,
        string name,
        DateTimeOffset created_at);
}
