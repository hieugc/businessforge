using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.Emitters.Models;
using BusinessForge.ModelGen.Output;
using static BusinessForge.ModelGen.Parsing.CommandLineOptions;

namespace BusinessForge.ModelGen.Cli;

internal sealed class ModelGenCommand(IManifestCompiler compiler, IModelSourceEmitter emitter)
{
    internal async Task RunAsync(string[] args)
    {
        var options = ParseArgs(args);
        var input = Required(options, "input");
        var schema = Required(options, "schema");
        var validateOnly = IsValidateOnly(options);
        var batch = await compiler.CompileAsync(input, schema);

        // Keep manifest diagnostics ahead of command-specific preview/output validation.
        ValidatePreviewOptions(options, validateOnly);
        if (validateOnly)
            new PreviewCommand(compiler).Run(options, batch);
        else
            Generate(options, batch.Manifests);
    }

    private void Generate(Dictionary<string, string> options, IReadOnlyList<ValidatedManifest> manifests)
    {
        var csharpDir = Required(options, "csharp");
        var typescriptDir = Required(options, "typescript");
        Directory.CreateDirectory(csharpDir);
        Directory.CreateDirectory(typescriptDir);
        var seenProjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var manifest in manifests)
        {
            var source = emitter.Emit(manifest);
            if (!seenProjects.Add(source.Project)) throw new InvalidOperationException($"Duplicate project: {source.Project}");
            GeneratedFileWriter.WriteIfChanged(Path.Combine(csharpDir, source.Prefix + ".g.cs"), source.CSharp);
            GeneratedFileWriter.WriteIfChanged(Path.Combine(typescriptDir, source.Project + ".generated.ts"), source.TypeScript);
            Console.WriteLine($"Generated models for {source.Project}: {source.EntityCount} entities, {source.TypeCount} custom types");
        }
    }
}
