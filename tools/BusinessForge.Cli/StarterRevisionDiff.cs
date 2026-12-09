using System.Text;
using System.Text.Json;

namespace BusinessForge.Cli;

internal static class StarterRevisionDiff
{
    private const string Inventory = "reports/source-inventory.json";
    private static readonly string[] CustomRoots =
        ["src/App.Domain/Custom/", "src/App.Application/Custom/", "src/App.Infrastructure/Custom/",
         "src/App.Web/Custom/", "frontend/src/Custom/"];
    private static readonly UTF8Encoding ExactUtf8 = new(false, true);

    internal static async Task<int> RunAsync(string project, string candidate, string outputRoot, string planRoot)
    {
        try
        {
            if (string.IsNullOrEmpty(project) || project.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
                throw new InvalidDataException("A starter project ID must be a single slug.");
            var source = Path.GetFullPath(candidate);
            var live = Path.GetFullPath(Path.Combine(outputRoot, project));
            if (string.Equals(source, live, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The candidate must be a different, freshly generated directory.");
            var approved = await VerifyStarterAsync(source, project, exact: true);
            var previous = Directory.Exists(live)
                ? await VerifyStarterAsync(live, project, exact: false)
                : new VerifiedInventory(new(StringComparer.Ordinal), new(StringComparer.OrdinalIgnoreCase));

            // Require the official generator's --previous pass so the original receipt also
            // covers carried Custom bytes. Do not rewrite release receipts at publication time.
            foreach (var (path, previousHash) in previous.Files)
            {
                if (!approved.Files.TryGetValue(path, out var approvedHash))
                    throw new InvalidDataException($"The candidate omitted '{path}'. Regenerate with --previous; deletions need review.");
                if (IsCustom(path, previous.Generated) &&
                    (!IsCustom(path, approved.Generated) || previousHash != approvedHash))
                    throw new InvalidDataException($"The candidate changed or claimed existing Custom source '{path}'.");
            }

            var baseDigest = AtomicGenerationPublication.InventoryDigest(previous.Files.Select(pair => (pair.Key, pair.Value)));
            var options = new GenerationOptions(project, source, ["starter"], Path.GetFullPath(outputRoot));
            var result = await GenerationCommands.DiffAsync(options, async (_, _, ct) =>
            {
                var files = new Dictionary<string, (string, bool)>(StringComparer.Ordinal);
                foreach (var (path, expected) in approved.Files)
                {
                    var bytes = await File.ReadAllBytesAsync(AtomicGenerationPublication.FilePath(source, path), ct);
                    if (AtomicGenerationPublication.Hash(bytes) != expected)
                        throw new InvalidDataException("The generated candidate changed during planning.");
                    files.Add(path, (ExactUtf8.GetString(bytes), IsCustom(path, approved.Generated)));
                }
                return files;
            }, Path.GetFullPath(planRoot), CancellationToken.None, baseDigest);
            var plan = result.Value ?? throw new InvalidDataException("Starter planning did not produce a change set.");
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                changeSetId = plan.ChangeSetId, projectId = plan.ProjectId, baseDigest = plan.BaseDigest,
                targetDigest = plan.TargetDigest, entries = plan.Entries.Count,
            }));
            return 0;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException or DecoderFallbackException or InvalidOperationException or KeyNotFoundException)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
    }

    private sealed record VerifiedInventory(Dictionary<string, string> Files, HashSet<string> Generated);

    private static async Task<VerifiedInventory> VerifyStarterAsync(string root, string project, bool exact)
    {
        var actual = await AtomicGenerationPublication.ReadInventoryAsync(root, CancellationToken.None);
        if (!actual.TryGetValue(Inventory, out var receiptHash) || !actual.ContainsKey("generation-plan.json"))
            throw new InvalidDataException("The starter is missing its generator plan or source inventory.");
        using var plan = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "generation-plan.json")));
        var generation = plan.RootElement.GetProperty("plan");
        if (generation.GetProperty("projectId").GetString() != project)
            throw new InvalidDataException("The starter inventory belongs to a different project.");
        var generated = generation.GetProperty("outputs").EnumerateArray()
            .Where(output => output.GetProperty("owner").GetString() == "Generated")
            .Select(output => output.GetProperty("relativePath").GetString()!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        using var receipt = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, Inventory)));
        if (receipt.RootElement.GetProperty("version").GetInt32() != 1)
            throw new InvalidDataException("Unsupported starter source inventory.");
        var expected = receipt.RootElement.GetProperty("files").EnumerateObject()
            .ToDictionary(item => item.Name, item => item.Value.GetString() ?? "", StringComparer.Ordinal);
        expected.Add(Inventory, receiptHash);
        if (expected.Any(item => (exact || !IsCustom(item.Key, generated)) &&
                                 (!actual.TryGetValue(item.Key, out var hash) || hash != item.Value))
            || actual.Keys.Any(path => !expected.ContainsKey(path) && (exact || !IsCustom(path, generated))))
            throw new InvalidDataException("The starter source, generated ownership or reviewed hashes differ from inventory.");
        return new VerifiedInventory(actual, generated);
    }

    private static bool IsCustom(string relative, HashSet<string> generated) =>
        !generated.Contains(relative) &&
        CustomRoots.Any(prefix => relative.StartsWith(prefix, StringComparison.Ordinal)) &&
        relative.Split('/').All(part => part.Length > 0 && !part.StartsWith('.') && part is not ("bin" or "obj")) &&
        Path.GetExtension(relative) is ".cs" or ".ts" or ".tsx" or ".css" &&
        !new[] { ".g.cs", ".g.ts", ".generated.ts", ".d.ts" }
            .Any(extension => relative.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
}
