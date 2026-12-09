extern alias StarterDomain;
extern alias StarterData;

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using App.Web.Generated;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Endpoints;
using CrmLead = StarterDomain::BusinessForge.Generated.Models.CrmLead;
using CrmDbContext = StarterData::BusinessForge.Generated.Persistence.CrmDbContext;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

static void Check(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}

const string DevDatabase = "businessforge_template_dev";
var supplied = Environment.GetEnvironmentVariable("BF_ASSIGN_DEV_PG");
await using var container = supplied is null ? new PostgreSqlBuilder("postgres:17-alpine").Build() : null;
if (container is not null) await container.StartAsync();
var connection = new NpgsqlConnectionStringBuilder(supplied ?? container!.GetConnectionString());
if (supplied is not null && (connection.Host != "127.0.0.1" || connection.Database != DevDatabase))
    throw new InvalidOperationException("Expected loopback and the designated BusinessForge dev database.");
await using var admin = new NpgsqlConnection(connection.ConnectionString);
await admin.OpenAsync();
var schema = "bf_assign_probe_" + Guid.NewGuid().ToString("N");

async Task Ddl(DbConnectionSpec op)
{
    // op.Command contains only fixed SQL plus the local GUID-derived schema name.
    await using var command = new NpgsqlCommand(op.Command, admin);
    await command.ExecuteNonQueryAsync();
}
await Ddl(new($"CREATE SCHEMA {schema}"));
connection.SearchPath = schema;
connection.Pooling = false;
try
{
    var options = new DbContextOptionsBuilder<CrmDbContext>().UseNpgsql(connection.ConnectionString).Options;
    var lead = Guid.NewGuid();
    var amountBad = Guid.NewGuid();
    var rollbackLead = Guid.NewGuid();
    await using (var db = new CrmDbContext(options))
    {
        var ddl = db.Database.GenerateCreateScript();
        if (ddl.Contains("\"public\".", StringComparison.OrdinalIgnoreCase) ||
            ddl.Contains("public.", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Generated DDL references the shared public schema.");
        await db.Database.ExecuteSqlRawAsync(ddl);
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync("outbox.sql"));
        foreach (var (id, amount) in new[] { (lead, 0m), (amountBad, -1m), (rollbackLead, 5m) })
            db.Add(new CrmLead { Id = id, Name = "Fixture", Source = "web", Amount = amount });
        await db.SaveChangesAsync();
    }

    var workspace = Guid.NewGuid();
    var editor = Guid.NewGuid();
    var member = Guid.NewGuid();
    var foreign = Guid.NewGuid();
    using var users = new FileUserStore(Directory.GetCurrentDirectory());
    using var memberships = new FileWorkspaceMembershipStore(Directory.GetCurrentDirectory());
    foreach (var (id, userWorkspace, role) in new[]
        { (editor, workspace, Role.Editor), (member, workspace, Role.Viewer), (foreign, Guid.NewGuid(), Role.Viewer) })
    {
        Check((await users.CreateAsync(new User { Id = id.ToString(), IsActive = true, Role = role, WorkspaceId = userWorkspace },
            default)).Succeeded, "Fixture user was not stored.");
        Check((await memberships.AddAsync(new WorkspaceMembership { UserId = id, WorkspaceId = userWorkspace, Role = role },
            default)).Succeeded, "Fixture membership was not stored.");
    }

    var identityBuilder = WebApplication.CreateBuilder();
    identityBuilder.WebHost.UseTestServer();
    identityBuilder.Services.AddSingleton(users);
    identityBuilder.Services.AddSingleton(memberships);
    identityBuilder.Services.AddSingleton<WorkspaceMembershipService>();
    identityBuilder.Services.AddSingleton<IWorkspaceAssignmentEligibility, WorkspaceAssignmentEligibility>();
    var signingKey = new SymmetricSecurityKey(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    var issuer = "businessforge";
    identityBuilder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = issuer,
            ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey, ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero, RoleClaimType = "role", NameClaimType = "sub",
        };
    });
    string Token(string kind)
    {
        var claims = new[]
        {
            new Claim("sub", editor.ToString()), new Claim("workspace_id", workspace.ToString()),
            new Claim("role", kind == "viewer" ? "Viewer" : "Editor"),
        };
        var token = new JwtSecurityToken(issuer: issuer, audience: kind == "wrong-audience" ? "another-api" : issuer,
            claims: claims, expires: DateTime.UtcNow.AddMinutes(kind == "expired" ? -1 : 5),
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
    identityBuilder.Services.AddAuthorization();
    await using var identity = identityBuilder.Build();
    identity.UseAuthentication();
    identity.UseAuthorization();
    identity.MapWorkspaceAssignmentEligibility();
    await identity.StartAsync();

    var appBuilder = WebApplication.CreateBuilder();
    appBuilder.WebHost.UseTestServer();
    appBuilder.Configuration["Auth:ControlApiBaseUrl"] = "https://fixture.invalid/";
    appBuilder.RegisterWorkspaceAssignment();
    appBuilder.Services.AddHttpClient("bf-workspace-assignment")
        .ConfigurePrimaryHttpMessageHandler(() => identity.GetTestServer().CreateHandler());
    appBuilder.Services.AddDbContextFactory<CrmDbContext>(o => o.UseNpgsql(connection.ConnectionString));
    await using var crm = appBuilder.Build();
    crm.MapWorkspaceAssignment(workspace);
    await crm.StartAsync();
    using var client = crm.GetTestClient();

    async Task<HttpResponseMessage> Send(Guid id, Guid owner, string? auth = "good-editor", string? tag = null,
        bool get = false)
    {
        var url = get ? $"/api/leads/{id:D}/assignment-version?ownerId={owner:D}" : $"/api/leads/{id:D}/assign";
        using var request = new HttpRequestMessage(get ? HttpMethod.Get : HttpMethod.Post, url);
        if (auth is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(auth));
        if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
        if (!get) request.Content = JsonContent.Create(new { ownerId = owner });
        return await client.SendAsync(request);
    }
    async Task<string> Version(Guid id)
    {
        using var response = await Send(id, member, get: true);
        Check(response.StatusCode == HttpStatusCode.NoContent, "Could not read authorized version.");
        return response.Headers.ETag?.Tag ?? throw new InvalidOperationException("Missing ETag.");
    }
    var tag = await Version(lead);
    using var anonymous = await Send(lead, member, null, tag);
    using var wrongActor = await Send(lead, member, "viewer", tag);
    using var wrongAudience = await Send(lead, member, "wrong-audience", tag);
    using var expired = await Send(lead, member, "expired", tag);
    using var wrongWorkspace = await Send(lead, foreign, tag: tag);
    using var missingTag = await Send(lead, member);
    using var invalidAmount = await Send(amountBad, member, tag: await Version(amountBad));
    Check((int)anonymous.StatusCode == 401 && (int)wrongActor.StatusCode == 403 &&
        (int)wrongAudience.StatusCode == 401 && (int)expired.StatusCode == 401 &&
        (int)wrongWorkspace.StatusCode == 422 && (int)missingTag.StatusCode == 428 &&
        (int)invalidAmount.StatusCode == 400, "A guarded case did not return the required response.");
    Check((await invalidAmount.Content.ReadAsStringAsync()).Contains("AMOUNT_MIN"), "Rule code was lost.");

    var attempts = await Task.WhenAll(Send(lead, member, tag: tag), Send(lead, member, tag: tag));
    Check(attempts.Count(r => (int)r.StatusCode == 204) == 1 && attempts.Count(r => (int)r.StatusCode == 412) == 1,
        "Concurrent AssignLead requests did not enforce xmin.");
    foreach (var response in attempts) response.Dispose();
    await using (var db = new CrmDbContext(options))
    {
        var outbox = await db.Database.SqlQueryRaw<string>("SELECT event_type AS \"Value\" FROM bf_execution_outbox").SingleAsync();
        var owners = await db.Set<CrmLead>().ToDictionaryAsync(item => item.Id, item => item.OwnerId);
        Check(outbox == "crm.lead.assigned" && owners[lead] == member && owners[amountBad] is null,
            "Lead and exactly one Notify record were not committed together.");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE bf_execution_outbox RENAME TO bf_fixture_outbox");
    }
    using var failedNotify = await Send(rollbackLead, member, tag: await Version(rollbackLead));
    Check((int)failedNotify.StatusCode == 503, "Failed outbox write was not surfaced.");
    await using (var db = new CrmDbContext(options))
        Check((await db.Set<CrmLead>().SingleAsync(item => item.Id == rollbackLead)).OwnerId is null,
              "Lead change survived the failed outbox write.");
    Check((await memberships.SetActiveAsync(member, false, default)).Succeeded, "Failed to revoke fixture membership.");
    using var revoked = await Send(rollbackLead, member, tag: tag.Replace(lead.ToString("N"), rollbackLead.ToString("N")));
    Check((int)revoked.StatusCode == 422, "Revoked member passed the live check.");
    Console.WriteLine($"PASS: CRM AssignLead / ControlApi / PostgreSQL {connection.Database}; permission, xmin, outbox, rollback.");
}
finally
{
    await Ddl(new($"DROP SCHEMA {schema} CASCADE"));
    Console.WriteLine("PASS: removed isolated acceptance schema.");
}

sealed record DbConnectionSpec(string Command);
