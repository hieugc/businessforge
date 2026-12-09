using System.Text.Json.Nodes;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// Exports EF Core DbContext.g.cs files from ModelGen --ef-preview output.
/// Replaces scripts/export_ef_contexts.py.
/// </summary>
public static class EfContextExporter
{
    public static int Run(string[] args)
    {
        string? input = null, schema = null, output = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--input" && i + 1 < args.Length) input = args[++i];
            else if (args[i] == "--schema" && i + 1 < args.Length) schema = args[++i];
            else if (args[i] == "--output" && i + 1 < args.Length) output = args[++i];
        }
        if (input is null || schema is null || output is null)
            throw new ArgumentException("Usage: export-ef-contexts --input <dir> --schema <file> --output <dir>");

        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var modelGenProj = Path.Combine(root, "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj");
        var runner = new BoundedProcessRunner();
        var res = runner.Run("dotnet", [
            "run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--",
            "--input", input, "--schema", schema, "--validate-only", "true", "--ef-preview", "true"
        ], root, root);
        if (res.ExitCode != 0)
            throw new InvalidOperationException("ModelGen ef-preview failed: " + res.Stdout + res.Stderr);

        Directory.CreateDirectory(output);
        var items = JsonNode.Parse(res.Stdout)!.AsArray();
        foreach (var item in items)
        {
            if (item is not JsonObject obj) continue;
            var projectId = obj["projectId"]!.GetValue<string>();
            var prefix = RuntimeTypes.Pascal(projectId);
            var source = obj["source"]!.GetValue<string>();
            File.WriteAllText(Path.Combine(output, $"{prefix}DbContext.g.cs"), source);
        }
        Console.WriteLine($"Exported {items.Count} EF DbContext file(s).");
        return 0;
    }
}
