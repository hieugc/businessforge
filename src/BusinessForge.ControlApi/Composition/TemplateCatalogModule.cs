using BusinessForge.ControlApi.Generated.TemplateCatalog;
using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusinessForge.ControlApi.Composition;

/// <summary>Opt-in workspace catalog; defaults to a separate schema in the metadata database.</summary>
internal static class TemplateCatalogModule
{
    internal const string MigrationArgument = "--migrate-template-catalog";
    private sealed record Binding(Guid WorkspaceId, string? SharedSchema);

    internal static void AddNativeTemplateCatalog(this WebApplicationBuilder builder)
    {
        var dedicated = builder.Configuration.GetConnectionString("TemplateCatalog");
        var workspace = builder.Configuration["TemplateCatalog:WorkspaceId"];
        if (string.IsNullOrWhiteSpace(dedicated) && string.IsNullOrWhiteSpace(workspace))
            return;
        if (!Guid.TryParse(workspace, out var workspaceId) || workspaceId == Guid.Empty)
            throw new InvalidOperationException("Configure a valid TemplateCatalog:WorkspaceId.");
        var metadata = builder.Configuration.GetConnectionString("Metadata");
        var shared = string.IsNullOrWhiteSpace(dedicated);
        var source = shared ? metadata : dedicated;
        if (string.IsNullOrWhiteSpace(source))
            throw new InvalidOperationException("Configure ConnectionStrings:Metadata for a shared catalog.");
        var target = new NpgsqlConnectionStringBuilder(source);
        if (string.IsNullOrWhiteSpace(target.Database))
            throw new InvalidOperationException("Template Catalog requires an explicit database name.");
        if (!shared && !string.IsNullOrWhiteSpace(metadata) &&
            string.Equals(new NpgsqlConnectionStringBuilder(metadata).Database, target.Database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("To share Metadata, omit ConnectionStrings:TemplateCatalog.");
        // Use only the bound workspace's schema; never fall back to public or another workspace.
        var schema = shared ? $"bf_templates_{workspaceId:N}" : null;
        if (schema is not null)
            target.SearchPath = schema;
        builder.Services.AddSingleton(new Binding(workspaceId, schema));
        builder.Services.AddDbContext<Forge_template_validationDbContext>(options => options.UseNpgsql(target.ConnectionString));
    }

    internal static async Task MigrateSharedTemplateCatalogAsync(this WebApplication app)
    {
        var schema = app.Services.GetService<Binding>()?.SharedSchema
            ?? throw new InvalidOperationException("The catalog migration requires shared Metadata configuration.");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Forge_template_validationDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync();
        // A workspace-derived UUID is the only schema input; serialize concurrent setup for that schema.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({schema}))");
        using var identifiers = new NpgsqlCommandBuilder();
        var createSchema = "CREATE SCHEMA IF NOT EXISTS " + identifiers.QuoteIdentifier(schema);
        await db.Database.ExecuteSqlRawAsync(createSchema);
        var table = schema + ".\"Template\"";
        var exists = await db.Database.SqlQuery<bool>(
            $"SELECT to_regclass({table}) IS NOT NULL AS \"Value\"").SingleAsync();
        if (!exists)
            await db.Database.ExecuteSqlRawAsync(db.Database.GenerateCreateScript());
        await tx.CommitAsync();
    }

    internal static void MapConfiguredTemplateCatalog(this WebApplication app)
    {
        if (app.Services.GetService<Binding>() is { } binding)
            app.MapTemplateCatalog(binding.WorkspaceId);
    }
}
