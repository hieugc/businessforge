using BusinessForge.ControlApi.Auth.Endpoints;
using BusinessForge.ControlApi.Endpoints;

namespace BusinessForge.ControlApi.Composition;

internal static class ControlApiRoutes
{
    internal static void MapControlApiRoutes(this WebApplication app)
    {
        app.MapHealthEndpoints();
        app.MapAuthEndpoints();
        app.MapGenerationEndpoints();
        app.MapSessionEndpoints();
        app.MapProjectEndpoints();
        app.MapRepositoryBindingEndpoints();
        app.MapReleaseEndpoints();
        app.MapOpsRegistryEndpoints();
        if (!string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Metadata")))
        {
            app.MapAcceptanceCaseEndpoints();
            app.MapAgentWorkbenchEndpoints();
            app.MapAgentEvaluationEndpoints();
            app.MapOperationsEcosystemEndpoints();
        }
        app.MapUserEndpoints();
        app.MapWorkspaceEndpoints();
        app.MapMcpHostEndpoints();
        app.MapWorkspaceAssignmentEligibility();
        app.MapConfiguredTemplateCatalog();
    }
}
