namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Emits generated Web Program.cs bootstrap with JWT auth, seeding, and endpoint mapping.
/// Split from RuntimeHttp to keep each emitter single-purpose and under 400 lines.
/// </summary>
public static class RuntimeProgramEmitter
{
    public static string EmitProgram(
        string projectId,
        bool hasQueries,
        bool hasActions = false,
        bool actionStartup = false,
        bool workspaceAssignment = false)
    {
        var prefix = RuntimeTypes.Pascal(projectId);
        var lines = new List<string>
        {
            "using App.Web;", "using App.Infrastructure.Seeding;", "using BusinessForge.Generated.Persistence;",
            "using Microsoft.EntityFrameworkCore;", "using Microsoft.Extensions.DependencyInjection;",
            "using System.Text.Json;", "using System.Text.Json.Serialization;",
            "var seedCommand = args.Length > 0 && args[0] == \"--seed-profile\";",
            "var migrateCommand = args.Length == 1 && args[0] == \"--migrate\";",
            "if (seedCommand && (args.Length != 2 || args[1] is not (\"reference\" or \"demo\" or \"test\")))",
            "    throw new ArgumentException(\"Usage: --seed-profile reference|demo|test\");",
            "var builder = WebApplication.CreateBuilder(seedCommand || migrateCommand ? Array.Empty<string>() : args);",
            "builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));",
            $"builder.Services.AddDbContext<{prefix}DbContext>(options =>",
            "    options.UseNpgsql(builder.Configuration.GetConnectionString(\"Application\")",
            "        ?? throw new InvalidOperationException(\"Configure ConnectionStrings__Application.\")));"
        };
        if (hasActions) lines.Insert(0, "using App.Web.Generated;");
        if (workspaceAssignment) lines = lines.Select(l => l.Replace(".AddDbContext<", ".AddDbContextFactory<", StringComparison.Ordinal)).ToList();
        if (actionStartup || workspaceAssignment)
        {
            var idx = lines.IndexOf("var builder = WebApplication.CreateBuilder(seedCommand || migrateCommand ? Array.Empty<string>() : args);");
            lines[idx] = "var builder = WebApplication.CreateBuilder(seedCommand || migrateCommand || verifyActions ? Array.Empty<string>() : args);";
            lines.Insert(idx, "var verifyActions = args.Length == 1 && args[0] == \"--verify-actions\";");
        }
        if (hasQueries || actionStartup)
        {
            lines.Insert(0, "using Microsoft.AspNetCore.Authentication.JwtBearer;");
            lines.AddRange([
                "var workspaceId = Guid.Empty;", "if (!seedCommand && !migrateCommand)", "{",
                "    var authority = builder.Configuration[\"Auth:Authority\"];",
                "    var audience = builder.Configuration[\"Auth:Audience\"];",
                "    var signingKeyPath = builder.Configuration[\"Auth:SigningKeyPemPath\"];",
                "    if (!Uri.TryCreate(authority, UriKind.Absolute, out var issuer) || issuer.Scheme != \"https\" || string.IsNullOrWhiteSpace(audience))",
                "        throw new InvalidOperationException(\"Configure Auth__Authority (HTTPS) and Auth__Audience.\");",
                "    if (!Guid.TryParse(builder.Configuration[\"Auth:WorkspaceId\"], out workspaceId) || workspaceId == Guid.Empty)",
                "        throw new InvalidOperationException(\"Configure Auth__WorkspaceId for the dedicated application database.\");",
                "    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>", "    {"
            ]);
            if (workspaceAssignment)
            {
                lines.AddRange([
                    "        options.Events.OnMessageReceived = context =>", "        {",
                    "            var name = context.HttpContext.GetEndpoint()?.Metadata",
                    "                .GetMetadata<Microsoft.AspNetCore.Routing.IEndpointNameMetadata>()?.EndpointName;",
                    "            if (name is \"crm_leads_assign\" or \"crm_leads_assignment_version\") context.NoResult();",
                    "            return Task.CompletedTask;", "        };"
                ]);
            }
            lines.AddRange([
                "        if (!string.IsNullOrWhiteSpace(signingKeyPath))",
                "        {",
                "            var rsa = System.Security.Cryptography.RSA.Create();",
                "            rsa.ImportFromPem(File.ReadAllText(signingKeyPath));",
                "            options.TokenValidationParameters.ValidIssuer = authority;",
                "            options.TokenValidationParameters.ValidAudience = audience;",
                "            options.TokenValidationParameters.IssuerSigningKey = new Microsoft.IdentityModel.Tokens.RsaSecurityKey(rsa);",
                "        }",
                "        else",
                "        {",
                "            options.Authority = authority;",
                "            options.Audience = audience;",
                "            options.RequireHttpsMetadata = true;",
                "        }",
                "        options.MapInboundClaims = false;",
                "        options.TokenValidationParameters.RoleClaimType = \"role\";",
                "        options.TokenValidationParameters.NameClaimType = \"sub\";",
                "    });", "    builder.Services.AddAuthorization();", "}"
            ]);
        }
        if (hasActions) lines.Add("builder.Services.AddBusinessActionHandlers();");
        if (actionStartup) lines.Add("if (!seedCommand && !migrateCommand) BusinessActionEndpoints.RegisterDeveloperHandlers(builder.Services);");
        if (workspaceAssignment) lines.Add("if (!seedCommand && !migrateCommand) builder.RegisterWorkspaceAssignment();");
        lines.AddRange([
            "var app = builder.Build();",
            "if (migrateCommand)", "{",
            "    await using var scope = app.Services.CreateAsyncScope();",
            $"    var db = scope.ServiceProvider.GetRequiredService<{prefix}DbContext>();",
            "    if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();",
            "    else await db.Database.EnsureCreatedAsync();",
            "    Console.WriteLine(\"{\\\"migrated\\\":true}\");",
            "    return;", "}",
            "if (seedCommand)", "{",
            "    await using var scope = app.Services.CreateAsyncScope();",
            $"    var db = scope.ServiceProvider.GetRequiredService<{prefix}DbContext>();",
            "    var result = await SeedFixtureApplier.ApplyAsync(db, args[1], CancellationToken.None);",
            "    Console.WriteLine(JsonSerializer.Serialize(result));",
            "    return;", "}"
        ]);
        if (hasQueries || actionStartup) lines.AddRange(["app.UseAuthentication();", "app.UseAuthorization();"]);
        if (hasQueries) lines.Add("app.MapBusinessQueries(workspaceId);");
        if (actionStartup) lines.Add("app.MapConfiguredBusinessActions(workspaceId);");
        if (workspaceAssignment) lines.Add("app.MapWorkspaceAssignment(workspaceId);");
        if (actionStartup || workspaceAssignment) lines.Add("if (verifyActions) { Console.WriteLine(\"Verified configured business actions.\"); return; }");
        lines.AddRange(["app.MapGet(\"/health\", () => Results.Ok(new { status = \"ok\", stage = \"query-starter\" }));", "app.Run();"]);
        return string.Join("\n", lines) + "\n";
    }
}
