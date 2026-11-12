using BusinessForge.ControlApi.Projects;

var builder = WebApplication.CreateBuilder(args);
var workspaceRoot = Environment.GetEnvironmentVariable("BUSINESSFORGE_ROOT")
    ?? Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));

builder.Services.AddSingleton(new ProjectRegistry(workspaceRoot));

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "BusinessForge.ControlApi" }));

app.MapGet("/api/projects", async (ProjectRegistry registry, CancellationToken cancellationToken) =>
    Results.Ok(await registry.ListAsync(cancellationToken)));

app.MapGet("/api/projects/{projectId}", async (
    string projectId,
    ProjectRegistry registry,
    CancellationToken cancellationToken) =>
{
    try
    {
        var project = await registry.GetAsync(projectId, cancellationToken);
        return project is null ? Results.NotFound() : Results.Ok(project);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapPost("/api/projects", async (
    CreateProjectRequest request,
    ProjectRegistry registry,
    CancellationToken cancellationToken) =>
{
    try
    {
        var project = await registry.CreateAsync(request, cancellationToken);
        return Results.Created($"/api/projects/{project.Id}", project);
    }
    catch (ProjectAlreadyExistsException exception)
    {
        return Results.Conflict(new { error = exception.Message });
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/projects/{projectId}/settings", async (
    string projectId,
    ProjectRegistry registry,
    CancellationToken cancellationToken) =>
{
    try
    {
        var settings = await registry.GetSettingsAsync(projectId, cancellationToken);
        return settings is null ? Results.NotFound() : Results.Ok(settings);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapPut("/api/projects/{projectId}/settings", async (
    string projectId,
    ProjectSettings settings,
    ProjectRegistry registry,
    CancellationToken cancellationToken) =>
{
    try
    {
        var updated = await registry.UpdateSettingsAsync(projectId, settings, cancellationToken);
        return updated is null ? Results.NotFound() : Results.Ok(updated);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.Run();
