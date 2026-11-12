using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var workspace = Environment.GetEnvironmentVariable("BUSINESSFORGE_ROOT")
    ?? Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", ".."));
var projectDirectory = Path.Combine(workspace, "business", "projects");

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "BusinessForge.ControlApi" }));
app.MapGet("/api/projects", () =>
{
    if (!Directory.Exists(projectDirectory)) return Results.Ok(Array.Empty<object>());
    var projects = Directory.GetFiles(projectDirectory, "*.json")
        .OrderBy(x => x, StringComparer.Ordinal)
        .Select(path =>
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            return new
            {
                id = root.GetProperty("project").GetString(),
                entityCount = root.GetProperty("entities").GetArrayLength(),
                file = Path.GetFileName(path)
            };
        }).ToArray();
    return Results.Ok(projects);
});

app.Run();
