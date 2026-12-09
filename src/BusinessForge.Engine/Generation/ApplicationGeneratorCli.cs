using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Generation;

public static partial class ApplicationGenerator
{
    private const string Usage = "Usage: generate-app <manifestPath> --output <targetDir> [--profile <path>] [--verify] [--previous <dir>] [--seed-fixture <path>] [--http-action <featureId>]";

    internal sealed record GenerationCliOptions(
        string Manifest, string Output, bool Verify, string? Previous,
        string? Profile, string? SeedFixture, IReadOnlyList<string> HttpActions);

    public static int RunCli(string[] args)
    {
        if (args is ["--help"])
        {
            Console.WriteLine(Usage);
            return 0;
        }

        var options = ParseCli(args);
        var repoRoot = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var result = Generate(repoRoot, options.Manifest, options.Output, options.Verify,
            options.Previous, options.Profile, options.SeedFixture, options.HttpActions);
        Console.WriteLine(result);
        return 0;
    }

    // Reject unsupported flags rather than silently omitting an explicit generation input.
    internal static GenerationCliOptions ParseCli(string[] args)
    {
        if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]) || args[0].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException(Usage);

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var actions = new List<string>();
        var verify = false;
        for (var i = 1; i < args.Length; i++)
        {
            var flag = args[i];
            if (flag == "--verify")
            {
                if (verify) throw new ArgumentException("Duplicate option: " + flag);
                verify = true;
                continue;
            }
            if (flag is not ("--output" or "--profile" or "--previous" or "--seed-fixture" or "--http-action"))
                throw new ArgumentException("Unknown option: " + flag);
            if (++i >= args.Length || string.IsNullOrWhiteSpace(args[i]) || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException("Missing value for option: " + flag);

            if (flag == "--http-action")
            {
                if (actions.Contains(args[i], StringComparer.Ordinal))
                    throw new ArgumentException("Duplicate HTTP action: " + args[i]);
                actions.Add(args[i]);
            }
            else if (!values.TryAdd(flag, args[i]))
                throw new ArgumentException("Duplicate option: " + flag);
        }

        if (!values.TryGetValue("--output", out var output))
            throw new ArgumentException("--output is required");
        return new GenerationCliOptions(args[0], output, verify, values.GetValueOrDefault("--previous"),
            values.GetValueOrDefault("--profile"), values.GetValueOrDefault("--seed-fixture"), actions);
    }
}
