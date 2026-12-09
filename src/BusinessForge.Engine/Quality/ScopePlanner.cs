using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Quality;

/// <summary>
/// Deterministic CI and local pre-push test scope selection from exact committed paths.
/// Replaces scripts/quality/ci_scope.py and scripts/quality/local_scope.py.
/// </summary>
public static partial class ScopePlanner
{
    private const string Studio = "src/BusinessForge.Studio/";
    private static readonly string[] ModelPrefixes =
    [
        Studio + "src/features/business-definition/",
        Studio + "src/features/entity-designer/",
        Studio + "src/features/review/",
    ];
    private static readonly HashSet<string> ModelFiles = new(
        [Studio + "tests/model-draft.test.mjs", Studio + "tests/permission-diff.test.mjs"],
        StringComparer.Ordinal);
    private static readonly HashSet<string> GenerationFiles = new(
        [Studio + "tests/generation-api.test.mjs"],
        StringComparer.Ordinal);
    private static readonly HashSet<string> LocalSourceSuffixes = new([".ts", ".tsx", ".css"], StringComparer.Ordinal);
    private static readonly HashSet<string> CrmSlice = new(
    [
        "scripts/crm_lead_crud_binding.py", "scripts/crm_lead_crud_contract.py",
        "src/BusinessForge.ModelGen/templates/backend/CrmLeadCrudEndpoints.cs.txt",
        "tests/Integration/generated_crm_lead_crud_smoke.py", "tests/Unit/test_crm_lead_crud_contract.py"
    ], StringComparer.Ordinal);
    private static readonly HashSet<string> QualitySlice = new(
    [
        ".githooks/pre-push", "scripts/quality/local_scope.py",
        "scripts/quality/run-scoped-push.sh", "tests/Unit/test_local_scope.py"
    ], StringComparer.Ordinal);

    [GeneratedRegex(@"\A[a-f0-9]{40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ShaRegex();

    public static int RunLocalScope(string[] args)
    {
        string? b = null, h = null;
        var shell = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--base" && i + 1 < args.Length) b = args[++i];
            else if (args[i] == "--head" && i + 1 < args.Length) h = args[++i];
            else if (args[i] == "--shell") shell = true;
        }
        if (b is null || h is null) return 2;

        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var (mode, tags, reason) = ChooseLocal(root, b, h);
        if (shell)
        {
            Console.WriteLine($"{mode} {(tags.Length > 0 ? string.Join(',', tags) : "-")}");
        }
        else
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                @base = b,
                head = h,
                mode,
                features = tags,
                reason
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        return 0;
    }

    public static int RunCiScope(string[] args)
    {
        string evt = "", r = "", b = "", h = "";
        var githubOutput = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--event" && i + 1 < args.Length) evt = args[++i];
            else if (args[i] == "--ref" && i + 1 < args.Length) r = args[++i];
            else if (args[i] == "--base" && i + 1 < args.Length) b = args[++i];
            else if (args[i] == "--head" && i + 1 < args.Length) h = args[++i];
            else if (args[i] == "--github-output") githubOutput = true;
        }
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var (mode, tags, reason) = ChooseCi(root, evt, r, b, h);
        if (githubOutput && Environment.GetEnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } ghOut)
        {
            File.AppendAllText(ghOut, $"mode={mode}\nfeatures={string.Join(',', tags)}\nreason={reason}\n");
        }
        Console.WriteLine(JsonSerializer.Serialize(new { mode, features = tags, reason }, new JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }

    public static (string Mode, string[] Features, string Reason) ClassifyStudio(IEnumerable<string> paths)
    {
        var features = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var tag = FeatureGroup(path);
            if (tag is null) return ("full", [], "shared or unclassified change");
            features.Add(tag);
        }
        return features.Count == 0
            ? ("full", [], "no reliable changed-file scope")
            : ("studio", features.OrderBy(f => f, StringComparer.Ordinal).ToArray(), "known Studio feature changes only");
    }

    public static (string Mode, string[] Features, string Reason) ClassifyLocal(IReadOnlyCollection<string> paths)
    {
        if (paths.Count == 0) return ("full", [], "no reliable changed-file scope");
        var files = paths.Where(p => !IsDocs(p)).ToHashSet(StringComparer.Ordinal);
        if (files.Count == 0) return ("docs", [], "documentation and task registry only");
        if (files.IsSubsetOf(QualitySlice)) return ("quality", [], "test-selector and hook changes only");
        if (files.IsSubsetOf(CrmSlice)) return ("crm-lead", [], "CRM Lead contract and known runtime slice");
        var (mode, tags, _) = ClassifyStudio(files);
        return mode == "studio"
            ? (mode, tags, "known Studio feature changes only")
            : ("full", [], "shared or unclassified files; no safe narrower dependency map");
    }

    private static string? FeatureGroup(string path)
    {
        if (ModelFiles.Contains(path)) return "studio-model";
        if (GenerationFiles.Contains(path)) return "studio-generation";
        var ext = Path.GetExtension(path);
        var parts = path.Split('/');
        if (!LocalSourceSuffixes.Contains(ext) || parts.Contains("generated") || Path.GetFileName(path).Contains(".generated.", StringComparison.Ordinal) || parts.Contains(".."))
            return null;
        if (ModelPrefixes.Any(p => path.StartsWith(p, StringComparison.Ordinal))) return "studio-model";
        if (path.StartsWith(Studio + "src/features/generation/", StringComparison.Ordinal)) return "studio-generation";
        return null;
    }

    private static bool IsDocs(string path) =>
        path is "README.md" or "AGENTS.md" or "tasks/tasks.json"
        || (path.StartsWith("docs/", StringComparison.Ordinal) && (path.EndsWith(".md", StringComparison.Ordinal) || path.EndsWith(".json", StringComparison.Ordinal)));

    private static (string Mode, string[] Features, string Reason) ChooseLocal(string root, string b, string h)
    {
        try
        {
            if (!ShaRegex().IsMatch(b) || !ShaRegex().IsMatch(h) || b == new string('0', 40) || h == new string('0', 40))
                return ("full", [], "cannot verify the exact changed-file comparison");
            RunGit(root, "merge-base", "--is-ancestor", b, h);
            var diff = RunGit(root, "diff", "--no-renames", "--name-only", "-z", b, h, "--");
            var paths = SplitNull(diff).Select(Encoding.UTF8.GetString).ToList();
            return ClassifyLocal(paths);
        }
        catch
        {
            return ("full", [], "cannot verify the exact changed-file comparison");
        }
    }

    private static (string Mode, string[] Features, string Reason) ChooseCi(string root, string evt, string r, string b, string h)
    {
        if (evt != "pull_request" && !(evt == "push" && r.StartsWith("refs/heads/work/", StringComparison.Ordinal)))
            return ("full", [], "main, manually dispatched or unsupported event");
        try
        {
            if (!ShaRegex().IsMatch(b) || !ShaRegex().IsMatch(h) || b == new string('0', 40) || h == new string('0', 40))
                return ("full", [], "missing exact commit SHA");
            RunGit(root, "merge-base", "--is-ancestor", b, h);
            var headActual = Encoding.UTF8.GetString(RunGit(root, "rev-parse", "HEAD")).Trim();
            if (headActual != h) return ("full", [], "checkout is not the tested commit");
            var diff = RunGit(root, "diff", "--no-renames", "--name-only", "-z", b, h, "--");
            return ClassifyStudio(SplitNull(diff).Select(Encoding.UTF8.GetString));
        }
        catch
        {
            return ("full", [], "cannot verify the exact changed-file comparison");
        }
    }

    private static byte[] RunGit(string root, params string[] args)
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
            if (raw[i] == 0) { if (i > start) yield return raw[start..i]; start = i + 1; }
        }
        if (start < raw.Length) yield return raw[start..];
    }
}
