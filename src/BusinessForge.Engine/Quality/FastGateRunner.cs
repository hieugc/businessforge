using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

/// <summary>
/// Fast syntax checks against the Git index or a committed tree.
/// </summary>
public static class FastGateRunner
{
    private static readonly HashSet<string> SupportedExtensions = new(
        [".json", ".py", ".xml", ".csproj", ".slnx", ".proj", ".props", ".targets", ".sh", ".yml", ".yaml"],
        StringComparer.OrdinalIgnoreCase);

    public static int Run(string[] args)
    {
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        bool staged;
        string? tree = null;
        if (args is ["--staged"]) staged = true;
        else if (args is ["--tree", var rev]) { staged = false; tree = rev; }
        else
        {
            Console.Error.WriteLine("Usage: fast <--staged|--tree <commit>>");
            return 2;
        }

        var count = 0;
        var failed = 0;
        try
        {
            foreach (var (path, oid) in EnumerateEntries(root, staged, tree))
            {
                var suffix = Path.GetExtension(path).ToLowerInvariant();
                if (!SupportedExtensions.Contains(suffix) && !path.StartsWith(".githooks/", StringComparison.Ordinal))
                    continue;
                count++;
                if (suffix == ".py")
                {
                    Console.Error.WriteLine($"{path}: repository tooling uses .NET or Bash; Python source is not supported.");
                    failed++;
                    continue;
                }
                try
                {
                    CheckBlob(root, path, oid, suffix);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"{path}: invalid {(suffix.Length > 0 ? suffix[1..] : "hook")} syntax or checker unavailable ({ex.GetType().Name})");
                    failed++;
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fast checks unavailable: {ex.Message}");
            return 2;
        }

        if (failed > 0) return 1;
        var label = staged ? "index" : tree!;
        Console.WriteLine($"Fast checks: {count}/{count} passed ({label}).");
        return 0;
    }

    private static IEnumerable<(string Path, string Oid)> EnumerateEntries(string root, bool staged, string? tree)
    {
        if (staged)
        {
            if (RunGitExitCode(root, "diff", "--cached", "--check") != 0)
                throw new InvalidOperationException("staged whitespace errors; inspect with git diff --cached --check");
            if (RunGitRaw(root, "ls-files", "--unmerged", "-z").Length > 0)
                throw new InvalidOperationException("the index contains unresolved conflicts");

            var changed = SplitNull(RunGitRaw(root, "diff", "--cached", "--name-only", "--diff-filter=ACMRT", "-z"))
                .Select(Encoding.UTF8.GetString)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var rec in SplitNull(RunGitRaw(root, "ls-files", "-s", "-z")))
            {
                var tab = Array.IndexOf(rec, (byte)'\t');
                if (tab < 0) continue;
                var meta = Encoding.ASCII.GetString(rec, 0, tab).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var path = Encoding.UTF8.GetString(rec, tab + 1, rec.Length - tab - 1);
                if (meta.Length >= 3 && meta[2] == "0" && changed.Contains(path) && meta[0] is "100644" or "100755")
                    yield return (path, meta[1]);
            }
            yield break;
        }

        var commit = Encoding.UTF8.GetString(RunGitRaw(root, "rev-parse", "--verify", "--end-of-options", tree + "^{commit}")).Trim();
        foreach (var rec in SplitNull(RunGitRaw(root, "ls-tree", "-r", "-z", commit)))
        {
            var tab = Array.IndexOf(rec, (byte)'\t');
            if (tab < 0) continue;
            var meta = Encoding.ASCII.GetString(rec, 0, tab).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var path = Encoding.UTF8.GetString(rec, tab + 1, rec.Length - tab - 1);
            if (meta.Length >= 3 && meta[1] == "blob" && meta[0] is "100644" or "100755")
                yield return (path, meta[2]);
        }
    }

    private static void CheckBlob(string root, string path, string oid, string suffix)
    {
        var data = RunGitRaw(root, "cat-file", "blob", oid);
        if (suffix == ".json")
        {
            var span = data.AsSpan();
            if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF) span = span[3..];
            using var _ = JsonDocument.Parse(data.AsMemory(span.Length < data.Length ? 3 : 0));
            return;
        }
        if (suffix is ".xml" or ".csproj" or ".slnx" or ".proj" or ".props" or ".targets")
        {
            using var ms = new MemoryStream(data);
            XDocument.Load(ms);
            return;
        }

        var isShell = suffix == ".sh" || path.StartsWith(".githooks/", StringComparison.Ordinal);
        var psi = new ProcessStartInfo(isShell ? "bash" : "ruby")
        {
            WorkingDirectory = root,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (isShell) psi.ArgumentList.Add("-n");
        else { psi.ArgumentList.Add("-rpsych"); psi.ArgumentList.Add("-e"); psi.ArgumentList.Add("Psych.parse_stream(STDIN.read)"); }

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Checker failed to start");
        proc.StandardInput.BaseStream.Write(data, 0, data.Length);
        proc.StandardInput.Close();
        proc.WaitForExit(15000);
        if (proc.ExitCode != 0)
            throw new InvalidOperationException(isShell ? "shell syntax error" : "YAML syntax error");
    }

    private static int RunGitExitCode(string root, params string[] args)
    {
        var psi = new ProcessStartInfo("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi)!;
        proc.WaitForExit();
        return proc.ExitCode;
    }

    private static byte[] RunGitRaw(string root, params string[] args)
    {
        var psi = new ProcessStartInfo("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("git failed to start");
        using var ms = new MemoryStream();
        proc.StandardOutput.BaseStream.CopyTo(ms);
        proc.WaitForExit();
        if (proc.ExitCode != 0) throw new InvalidOperationException($"git {args[0]} failed");
        return ms.ToArray();
    }

    private static IEnumerable<byte[]> SplitNull(byte[] raw)
    {
        var start = 0;
        for (var i = 0; i < raw.Length; i++)
        {
            if (raw[i] == 0)
            {
                if (i > start) yield return raw[start..i];
                start = i + 1;
            }
        }
        if (start < raw.Length) yield return raw[start..];
    }
}
