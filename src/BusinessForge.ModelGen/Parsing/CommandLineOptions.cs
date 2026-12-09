namespace BusinessForge.ModelGen.Parsing;

internal static class CommandLineOptions
{
    internal static Dictionary<string, string> ParseArgs(string[] args)
    {
        if (args.Length % 2 != 0) throw new ArgumentException("Arguments must be --name value pairs");
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException("Expected --flag");
            if (!dict.TryAdd(args[i][2..], args[i + 1])) throw new ArgumentException("Duplicate option " + args[i]);
        }
        return dict;
    }

    internal static string Required(Dictionary<string, string> args, string name) =>
        args.TryGetValue(name, out var value) && value.Length > 0 ? value : throw new ArgumentException($"Missing --{name}");

    private static readonly string[] PreviewOperations =
    [
        "flow-simulate", "async-flow-preview", "workflow-preview", "workflow-scenario", "rule-scenario", "permissions-preview", "permission-role",
        "rules-preview", "ir-preview", "ir-diff", "ef-preview", "plan-preview",
        "inspection-preview", "migration-review", "seed-preview"
    ];

    internal static bool IsValidateOnly(Dictionary<string, string> argsMap)
    {
        var validateOnly = argsMap.TryGetValue("validate-only", out var validateFlag) && validateFlag == "true";
        if (argsMap.TryGetValue("validate-only", out validateFlag) && validateFlag is not ("true" or "false"))
            throw new ArgumentException("--validate-only must be true or false");
        return validateOnly;
    }

    internal static void ValidatePreviewOptions(Dictionary<string, string> argsMap, bool validateOnly)
    {
        if (!validateOnly && PreviewOperations.Any(argsMap.ContainsKey))
            throw new ArgumentException("Preview options require --validate-only true");
        if (argsMap.ContainsKey("state") && !argsMap.ContainsKey("workflow-preview"))
            throw new ArgumentException("--state requires --workflow-preview");
        if (argsMap.ContainsKey("permission-feature") || argsMap.ContainsKey("permission-action"))
        {
            if (!argsMap.ContainsKey("permission-role") ||
                !argsMap.ContainsKey("permission-feature") ||
                !argsMap.ContainsKey("permission-action"))
                throw new ArgumentException("--permission-role, --permission-feature and --permission-action must be provided together");
        }
        if (argsMap.TryGetValue("async-flow-preview", out var asyncFlow) && asyncFlow != "true")
            throw new ArgumentException("--async-flow-preview must be true");
        if (argsMap.TryGetValue("rules-preview", out var rulesPreviewFlag) && rulesPreviewFlag != "true")
            throw new ArgumentException("--rules-preview must be true");
        if (argsMap.TryGetValue("ir-preview", out var irPreviewFlag) && irPreviewFlag != "true")
            throw new ArgumentException("--ir-preview must be true");
        if ((argsMap.TryGetValue("ir-diff", out var previousInput) || argsMap.TryGetValue("migration-review", out previousInput)) && !Directory.Exists(previousInput))
            throw new InvalidOperationException($"Previous manifest directory does not exist: {previousInput}");
        if (argsMap.TryGetValue("ef-preview", out var efFlag) && efFlag != "true")
            throw new ArgumentException("--ef-preview must be true");
        if (argsMap.TryGetValue("inspection-preview", out var inspectionFlag) && inspectionFlag != "true")
            throw new ArgumentException("--inspection-preview must be true");
        if (PreviewOperations.Count(argsMap.ContainsKey) > 1)
            throw new ArgumentException("Choose only one preview operation");
    }
}
