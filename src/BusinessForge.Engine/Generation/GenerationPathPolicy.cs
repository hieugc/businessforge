namespace BusinessForge.Engine.Generation;

internal static class GenerationPathPolicy
{
    internal static void RequireNewTreeOutsidePrevious(string target, string previous)
    {
        var output = CanonicalPath(target);
        var source = CanonicalPath(previous);
        var compare = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (output.Equals(source, compare) ||
            output.StartsWith(Path.TrimEndingDirectorySeparator(source) + Path.DirectorySeparatorChar, compare))
            throw new InvalidOperationException("Output must be outside previous source");
    }

    private static string CanonicalPath(string path, int linkDepth = 0)
    {
        if (linkDepth > 40) throw new IOException("Too many symbolic links in generation path");
        // Walk components before processing ".." so junctions and symlink aliases cannot bypass the guard.
        var absolute = Path.IsPathFullyQualified(path) ? path : Path.Combine(Directory.GetCurrentDirectory(), path);
        var current = Path.GetPathRoot(absolute) ?? throw new ArgumentException("Invalid local path");
        var parts = absolute[current.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (part == ".") continue;
            if (part == "..")
            {
                current = Directory.GetParent(current)?.FullName ?? current;
                continue;
            }

            current = Path.Combine(current, part);
            var info = new DirectoryInfo(current);
            if (info.LinkTarget is not null)
            {
                var resolved = info.ResolveLinkTarget(returnFinalTarget: false)?.FullName
                    ?? throw new IOException("Cannot resolve generation path " + current);
                current = CanonicalPath(resolved, linkDepth + 1);
            }
        }
        return Path.TrimEndingDirectorySeparator(current);
    }
}
