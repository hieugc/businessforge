using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BusinessForge.Engine.Quality;
using BusinessForge.Engine.Registry;

namespace BusinessForge.Engine.Cli;

internal static class ShellOperations
{
    internal static int Run(string[] args)
    {
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        switch (args)
        {
            case ["check-project-link", var slug]:
                CheckLink(root, slug);
                return 0;
            case ["write-project-link", var slug, var source, var kind, var sha]:
                WriteLink(root, slug, source, kind, sha);
                return 0;
            case ["write-push-receipt", var generationId, var sha]:
                if (!Regex.IsMatch(generationId, @"\ABF-[A-Za-z0-9_-]+-[0-9]{6,}\z") || !ValidSha(sha))
                    throw new ArgumentException("Invalid receipt ID or commit");
                var folder = AgentPipelineState.Safe(root, ".businessforge");
                Directory.CreateDirectory(folder);
                AgentPipelineState.Write(AgentPipelineState.Safe(folder, "last-push.json"), new { generationId, mainSha = sha });
                return 0;
            default:
                throw new ArgumentException("Unknown shell-ops operation");
        }
    }

    private static void CheckLink(string root, string slug) => _ = ReadLink(root, slug);

    private static (string Path, JsonObject Registry) ReadLink(string root, string slug)
    {
        if (!Regex.IsMatch(slug, @"\A[a-z][a-z0-9_]{0,62}\z"))
            throw new ArgumentException("Invalid project slug");
        var file = AgentPipelineState.Safe(root, "config", "integrations", "connected-projects.json");
        var record = JsonNode.Parse(File.ReadAllText(file))?.AsObject()
            ?? throw new InvalidDataException("Connected-project registry is not an object");
        if (record.ContainsKey(slug)) throw new InvalidOperationException("Project slug is already registered: " + slug);
        return (file, record);
    }

    private static void WriteLink(string root, string slug, string source, string kind, string sha)
    {
        if (kind is not ("clone" or "local-link") || !ValidSha(sha) || string.IsNullOrWhiteSpace(source) || source.Contains('\n'))
            throw new ArgumentException("Invalid linked-project metadata");
        // Different slugs share one registry; keep this lock outside the tracked repository.
        var registry = AgentPipelineState.Safe(root, "config", "integrations", "connected-projects.json");
        var lockPath = Path.Combine(Path.GetTempPath(), "businessforge-connected-projects-" + AgentPipelineState.Hash(registry) + ".lock");
        if (new FileInfo(lockPath).LinkTarget is not null) throw new IOException("Refusing symbolic link for registry lock");
        using var guard = AgentPipelineState.ExclusiveFile(lockPath);
        var (path, data) = ReadLink(root, slug);
        data[slug] = new JsonObject { ["source"] = source, ["kind"] = kind,
            ["worktree"] = $"connected-projects/{slug}", ["headSha"] = sha };
        AgentPipelineState.Write(path, data);
    }

    private static bool ValidSha(string sha) => Regex.IsMatch(sha, @"\A[0-9a-f]{40}\z");
}
