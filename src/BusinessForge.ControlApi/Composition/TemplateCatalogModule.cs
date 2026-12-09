using BusinessForge.ControlApi.Generated.TemplateCatalog;
using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BusinessForge.ControlApi.Composition;

/// <summary>Opt-in connection from the current workspace to its dedicated catalog database.</summary>
internal static class TemplateCatalogModule
{
    private sealed record Binding(Guid WorkspaceId);

    internal static void AddNativeTemplateCatalog(this WebApplicationBuilder builder)
    {
        var connection = builder.Configuration.GetConnectionString("TemplateCatalog");
        var workspace = builder.Configuration["TemplateCatalog:WorkspaceId"];
        if (string.IsNullOrWhiteSpace(connection) && string.IsNullOrWhiteSpace(workspace))
            return;
        if (string.IsNullOrWhiteSpace(connection) || !Guid.TryParse(workspace, out var workspaceId) || workspaceId == Guid.Empty)
            throw new InvalidOperationException("Configure both ConnectionStrings:TemplateCatalog and TemplateCatalog:WorkspaceId.");
        var target = new NpgsqlConnectionStringBuilder(connection);
        var metadataConnection = builder.Configuration.GetConnectionString("Metadata");
        if (string.IsNullOrWhiteSpace(target.Database) ||
            (!string.IsNullOrWhiteSpace(metadataConnection) &&
             string.Equals(new NpgsqlConnectionStringBuilder(metadataConnection).Database, target.Database, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Template Catalog requires a dedicated database, not the Control API metadata database.");
        builder.Services.AddSingleton(new Binding(workspaceId));
        builder.Services.AddDbContext<Forge_template_validationDbContext>(options => options.UseNpgsql(connection));
    }

    internal static void MapConfiguredTemplateCatalog(this WebApplication app)
    {
        if (app.Services.GetService<Binding>() is { } binding)
            app.MapTemplateCatalog(binding.WorkspaceId);
    }
}
