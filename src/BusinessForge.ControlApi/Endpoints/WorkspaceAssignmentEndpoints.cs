using System.Security.Claims;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;

namespace BusinessForge.ControlApi.Endpoints;

public static class WorkspaceAssignmentEndpoints
{
    public static void MapWorkspaceAssignmentEligibility(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/workspace/members/{memberId:guid}/assignment-eligibility",
            async Task<IResult> (Guid memberId, ClaimsPrincipal user, HttpContext http,
                IWorkspaceAssignmentEligibility eligibility, CancellationToken ct) =>
            {
                // Only the authenticated Editor scope is accepted; no workspace override in the URL or body.
                http.Response.Headers.CacheControl = "no-store";
                var identities = user.Identities.Where(identity => identity.IsAuthenticated).Take(2).ToArray();
                if (identities.Length != 1 || !identities[0].HasClaim(identities[0].RoleClaimType, nameof(Role.Editor)) ||
                    !TryClaim(identities[0], "sub", out var actor) ||
                    !TryClaim(identities[0], "workspace_id", out var workspace))
                    return Results.Forbid();

                var decision = await eligibility.CheckAsync(workspace, actor, memberId, ct);
                if (decision == WorkspaceAssignmentDecision.Eligible)
                {
                    http.Response.Headers["X-BF-Verified-Actor"] = actor.ToString("D");
                    http.Response.Headers["X-BF-Verified-Workspace"] = workspace.ToString("D");
                    return Results.NoContent();
                }

                return decision == WorkspaceAssignmentDecision.Ineligible ? Results.NotFound() : Results.Forbid();
            })
            .RequireAuthorization()
            .WithName("workspace_member_assignment_eligibility")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }

    private static bool TryClaim(ClaimsIdentity identity, string name, out Guid value)
    {
        var claims = identity.FindAll(name).Take(2).ToArray();
        value = Guid.Empty;
        return claims.Length == 1 && Guid.TryParse(claims[0].Value, out value) && value != Guid.Empty;
    }
}
