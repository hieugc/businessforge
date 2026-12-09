using System.ComponentModel;

namespace BusinessForge.Engine.Quality;

/// <summary>Local Git evidence only; cached upstream counts do not contact the server.</summary>
internal static class PipelineGitStatus
{
    internal sealed record Summary(string Status, bool? Dirty, int? StagedEntries, int? UnstagedEntries,
        int? UntrackedEntries, int? UnmergedEntries, int? AheadOfCachedUpstream, int? BehindCachedUpstream,
        string ComparedAgainst);

    internal static Summary Read(string root)
    {
        try
        {
            var prefix = Invoke("rev-parse", "--show-prefix");
            if (prefix.ExitCode != 0 || prefix.Stdout.TrimEnd('\r', '\n').Length != 0)
                return Unavailable();
            var status = Invoke("status", "--porcelain=v1", "-z", "--untracked-files=normal", "--renames");
            if (status.ExitCode != 0) return Unavailable();
            var entries = status.Stdout.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            int staged = 0, unstaged = 0, untracked = 0, unmerged = 0;
            for (var i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry.Length < 4 || entry[2] != ' ') return Unavailable();
                var x = entry[0];
                var y = entry[1];
                if (x == '?' && y == '?') { untracked++; continue; }
                if (x == 'U' || y == 'U' || (x, y) is ('D', 'D') or ('A', 'A'))
                { unmerged++; continue; }
                if (x != ' ') staged++;
                if (y != ' ') unstaged++;
                // In porcelain -z the other path of a rename/copy is a separate NUL field.
                if (x is 'R' or 'C' || y is 'R' or 'C')
                    if (++i >= entries.Length) return Unavailable();
            }

            var comparison = Invoke("rev-list", "--left-right", "--count", "HEAD...@{upstream}");
            var fields = comparison.Stdout.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var known = comparison.ExitCode == 0 && fields.Length == 2 &&
                int.TryParse(fields[0], out _) && int.TryParse(fields[1], out _);
            return new("AVAILABLE", staged + unstaged + untracked + unmerged > 0, staged, unstaged,
                untracked, unmerged, known ? int.Parse(fields[0]) : null, known ? int.Parse(fields[1]) : null,
                known ? "CACHED_UPSTREAM" : "UNKNOWN_UPSTREAM");
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or TimeoutException)
        {
            return Unavailable();
        }

        BusinessForge.Engine.Generation.BoundedProcessResult Invoke(params string[] args) =>
            LocalToolProcess.Run("git", ["--no-optional-locks", .. args], root, timeout: 5);
    }

    private static Summary Unavailable() =>
        new("UNAVAILABLE", null, null, null, null, null, null, null, "UNKNOWN_UPSTREAM");
}
