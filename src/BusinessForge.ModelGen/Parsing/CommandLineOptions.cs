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
}
