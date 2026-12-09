using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;

namespace BusinessForge.TestGen;

public static partial class Program
{
    private static async Task<int> RunEmitDomainAsync(string[] args)
    {
        if (!TryParseDomainOptions(args, out var framework, out var app, out var output))
        {
            Console.Error.WriteLine("Expected --framework xunit|nunit and optional paired --generated-app directory --output file.");
            return 2;
        }

        var (root, sha) = await LoadManifestAsync(args[1]);
        var bound = DomainTestEmitter.BindCases(ExtractCasesFromManifest(root), root, sha);
        if (bound.Status != ContractStatus.Success || bound.Value is null)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(bound.Diagnostics));
            return 2;
        }

        var frameworkName = framework == TestFrameworkKind.XUnit ? "xunit" : "nunit";
        if (app is null)
        {
            var preview = DomainTestEmitter.Emit(bound.Value, framework);
            Console.WriteLine(JsonSerializer.Serialize(new {
                preview.RelativePath, preview.Sha256, mappingsCount = preview.Mappings.Count,
                framework = frameworkName, previewOnly = true, executableMappingsCount = 0
            }));
            return 0;
        }

        try
        {
            var reportPath = Path.Combine(app, "reports", "runtime-capabilities.json");
            if (!File.Exists(Path.Combine(app, "src", "App.Application", "Validation", "BusinessValidation.g.cs")))
                throw new InvalidOperationException("Generated application does not contain BusinessValidation.g.cs.");
            using var report = JsonDocument.Parse(await File.ReadAllTextAsync(reportPath));
            using var generation = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(app, "generation-plan.json")));
            if (!generation.RootElement.TryGetProperty("plan", out var plan) ||
                GetString(plan, "projectId") != bound.Value.ProjectId)
                throw new InvalidOperationException("Generated app project does not match the canonical manifest.");
            var executable = StoredValidatorTestBindings.Bind(bound.Value, root, report.RootElement);
            if (executable.Bindings.Count == 0)
            {
                Console.Error.WriteLine(JsonSerializer.Serialize(executable.Rejected));
                return 2;
            }

            var emitted = DomainTestEmitter.Emit(executable.Plan, framework, executable.Bindings);
            if (emitted.Mappings.Select(mapping => mapping.FullyQualifiedName).Distinct(StringComparer.Ordinal).Count() != emitted.Mappings.Count)
                throw new InvalidOperationException("Canonical case IDs collide as generated C# test names.");
            await using (var stream = new FileStream(output!, FileMode.CreateNew))
                await stream.WriteAsync(Encoding.UTF8.GetBytes(emitted.SourceCode));
            Console.WriteLine(JsonSerializer.Serialize(new {
                emitted.RelativePath, emitted.Sha256, mappingsCount = emitted.Mappings.Count,
                framework = frameworkName, previewOnly = false, mappings = emitted.Mappings,
                rejected = executable.Rejected
            }));
            return 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
    }

    private static bool TryParseDomainOptions(string[] args, out TestFrameworkKind framework,
        out string? app, out string? output)
    {
        framework = TestFrameworkKind.XUnit;
        app = output = null;
        var options = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 2; index < args.Length; index++)
        {
            var raw = args[index].Split('=', 2);
            var name = raw[0];
            if (!options.Add(name) || (raw.Length == 1 && index + 1 >= args.Length)) return false;
            var value = raw.Length == 2 ? raw[1] : args[++index];
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal)) return false;
            switch (name)
            {
                case "--framework" when value.Equals("xunit", StringComparison.OrdinalIgnoreCase):
                    framework = TestFrameworkKind.XUnit;
                    break;
                case "--framework" when value.Equals("nunit", StringComparison.OrdinalIgnoreCase):
                    framework = TestFrameworkKind.NUnit;
                    break;
                case "--generated-app": app = value; break;
                case "--output": output = value; break;
                default: return false;
            }
        }
        return (app is null) == (output is null);
    }
}
