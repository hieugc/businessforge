using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Endpoints;

public sealed class WorkspaceAssignmentEligibilityTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("bf-assignment-").FullName;
    private static readonly Guid WorkspaceId = Guid.NewGuid();
    private static readonly Guid EditorId = Guid.NewGuid();
    private static readonly Guid ViewerId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();

    [Fact]
    public async Task Endpoint_UsesLiveWorkspaceMembershipWithoutExposingUserData()
    {
        var foreign = Guid.NewGuid();
        var active = Guid.NewGuid();
        var inactiveUser = Guid.NewGuid();
        var revokedMembership = Guid.NewGuid();
        var inconsistentRole = Guid.NewGuid();
        var otherWorkspace = Guid.NewGuid();
        using var users = new FileUserStore(root);
        using var memberships = new FileWorkspaceMembershipStore(root);

        async Task Store(Guid id, Guid workspace, Role role, bool enabled = true, bool member = true,
            Role? membershipRole = null)
        {
            var ct = CancellationToken.None;
            Assert.True((await users.CreateAsync(new User
            {
                Id = id.ToString(), UserName = "Fixture User", PasswordHash = "fixture-secret",
                WorkspaceId = workspace, Role = role, IsActive = enabled,
            }, ct)).Succeeded);
            Assert.True((await memberships.AddAsync(new WorkspaceMembership
            {
                UserId = id, WorkspaceId = workspace, Role = membershipRole ?? role, IsActive = member,
            }, ct)).Succeeded);
        }

        await Store(EditorId, WorkspaceId, Role.Editor);
        await Store(ViewerId, WorkspaceId, Role.Viewer);
        await Store(AdminId, WorkspaceId, Role.Admin);
        await Store(active, WorkspaceId, Role.Viewer);
        await Store(inactiveUser, WorkspaceId, Role.Viewer, enabled: false);
        await Store(revokedMembership, WorkspaceId, Role.Viewer, member: false);
        await Store(inconsistentRole, WorkspaceId, Role.Viewer, membershipRole: Role.Editor);
        await Store(otherWorkspace, foreign, Role.Viewer);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(users);
        builder.Services.AddSingleton(memberships);
        builder.Services.AddSingleton<WorkspaceMembershipService>();
        builder.Services.AddSingleton<IWorkspaceAssignmentEligibility, WorkspaceAssignmentEligibility>();
        builder.Services.AddAuthentication("Fixture").AddScheme<AuthenticationSchemeOptions, TestAuth>("Fixture", null);
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapWorkspaceAssignmentEligibility();
        await app.StartAsync();
        using var client = app.GetTestClient();

        async Task Check(string? actor, Guid candidate, HttpStatusCode status)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"/api/workspace/members/{candidate:D}/assignment-eligibility");
            if (actor is not null)
                request.Headers.Add("X-Fixture-Identity", actor);
            using var response = await client.SendAsync(request);
            Assert.Equal(status, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsStringAsync());
            if (status is HttpStatusCode.NoContent or HttpStatusCode.NotFound)
                Assert.True(response.Headers.CacheControl?.NoStore);
        }

        await Check(null, active, HttpStatusCode.Unauthorized);
        await Check("viewer", active, HttpStatusCode.Forbidden);
        await Check("admin", active, HttpStatusCode.Forbidden);
        await Check("stale-editor", active, HttpStatusCode.Forbidden);
        await Check("duplicate-workspace", active, HttpStatusCode.Forbidden);
        await Check("editor", active, HttpStatusCode.NoContent);
        foreach (var unavailable in new[] { inactiveUser, revokedMembership, inconsistentRole, otherWorkspace, Guid.NewGuid() })
            await Check("editor", unavailable, HttpStatusCode.NotFound);

        Assert.True((await memberships.SetActiveAsync(active, false, CancellationToken.None)).Succeeded);
        await Check("editor", active, HttpStatusCode.NotFound);
        Assert.True((await memberships.SetActiveAsync(EditorId, false, CancellationToken.None)).Succeeded);
        await Check("editor", active, HttpStatusCode.Forbidden);
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    private sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var mode = Request.Headers["X-Fixture-Identity"].ToString();
            if (string.IsNullOrEmpty(mode))
                return Task.FromResult(AuthenticateResult.NoResult());

            var (actor, role) = mode switch
            {
                "viewer" => (ViewerId, Role.Viewer),
                "admin" => (AdminId, Role.Admin),
                "stale-editor" => (ViewerId, Role.Editor),
                _ => (EditorId, Role.Editor),
            };
            var claims = new List<Claim>
            {
                new("workspace_id", WorkspaceId.ToString()),
                new("sub", actor.ToString()), new("role", role.ToString())
            };
            if (mode == "duplicate-workspace") claims.Add(new("workspace_id", Guid.NewGuid().ToString()));
            var identity = new ClaimsIdentity(claims, Scheme.Name, "sub", "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
