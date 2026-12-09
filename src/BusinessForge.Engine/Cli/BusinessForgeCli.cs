using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BusinessForge.Engine.Generation;

namespace BusinessForge.Engine.Cli;

/// <summary>
/// Explicit, non-destructive BusinessForge project and generated-source CLI.
/// Replaces scripts/businessforge_cli.py.
/// </summary>
public static partial class BusinessForgeCli
{
    [GeneratedRegex(@"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Regex();

    public static string EnsureGeneratedDirectory(string path)
    {
        if (!Directory.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Expected an existing, non-symlink generated directory");
        return Path.GetFullPath(path);
    }

    public static JsonObject DiffInventories(Dictionary<string, string> oldFiles, Dictionary<string, string> newFiles) => new()
    {
        ["added"] = new JsonArray(newFiles.Keys.Except(oldFiles.Keys).OrderBy(k => k, StringComparer.Ordinal).Select(k => JsonValue.Create(k)).ToArray()),
        ["removed"] = new JsonArray(oldFiles.Keys.Except(newFiles.Keys).OrderBy(k => k, StringComparer.Ordinal).Select(k => JsonValue.Create(k)).ToArray()),
        ["modified"] = new JsonArray(oldFiles.Keys.Intersect(newFiles.Keys).Where(k => oldFiles[k] != newFiles[k]).OrderBy(k => k, StringComparer.Ordinal).Select(k => JsonValue.Create(k)).ToArray()),
        ["unchanged"] = new JsonArray(oldFiles.Keys.Intersect(newFiles.Keys).Where(k => oldFiles[k] == newFiles[k]).OrderBy(k => k, StringComparer.Ordinal).Select(k => JsonValue.Create(k)).ToArray())
    };

    public static JsonObject DiffSources(string previousDir, string currentDir)
    {
        var oldInv = GenerationArtifacts.Inventory(EnsureGeneratedDirectory(previousDir))["files"]!.AsObject()
            .ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<string>(), StringComparer.Ordinal);
        var newInv = GenerationArtifacts.Inventory(EnsureGeneratedDirectory(currentDir))["files"]!.AsObject()
            .ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<string>(), StringComparer.Ordinal);
        return DiffInventories(oldInv, newInv);
    }

    public static JsonObject WriteDiffReceipt(string previousDir, string currentDir, string receiptPath)
    {
        var prev = EnsureGeneratedDirectory(previousDir);
        var curr = EnsureGeneratedDirectory(currentDir);
        var receipt = Path.GetFullPath(receiptPath);
        if (receipt.StartsWith(prev + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || receipt.StartsWith(curr + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Write diff receipts outside both reviewed source trees");

        var baseFiles = GenerationArtifacts.Inventory(prev)["files"]!.AsObject()
            .ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<string>(), StringComparer.Ordinal);
        var candFiles = GenerationArtifacts.Inventory(curr)["files"]!.AsObject()
            .ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<string>(), StringComparer.Ordinal);

        static string? OptionalDigest(string dir)
        {
            var p = Path.Combine(dir, GenerationArtifacts.InventoryPath);
            return File.Exists(p) ? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(p))) : null;
        }

        var payload = new JsonObject
        {
            ["version"] = 1,
            ["base"] = JsonNode.Parse(JsonSerializer.Serialize(baseFiles)),
            ["candidate"] = JsonNode.Parse(JsonSerializer.Serialize(candFiles)),
            ["baseInventorySha256"] = OptionalDigest(prev),
            ["candidateInventorySha256"] = OptionalDigest(curr)
        };
        var raw = Encoding.UTF8.GetBytes(payload.ToJsonString() + "\n");
        Directory.CreateDirectory(Path.GetDirectoryName(receipt)!);
        using (var fs = new FileStream(receipt, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            fs.Write(raw, 0, raw.Length);

        var diff = DiffInventories(baseFiles, candFiles);
        diff["review"] = receipt;
        diff["reviewSha256"] = Convert.ToHexStringLower(SHA256.HashData(raw));
        return diff;
    }

    public static JsonObject ApplySnapshot(string sourceDir, string destinationDir, string? reviewPath = null, string? expectedHash = null)
    {
        var src = EnsureGeneratedDirectory(sourceDir);
        var dest = Path.GetFullPath(destinationDir);
        if (File.Exists(dest) || Directory.Exists(dest))
            throw new InvalidOperationException("Destination already exists; apply requires a new target path");

        if (reviewPath is not null)
        {
            if (string.IsNullOrEmpty(expectedHash) || !Sha256Regex().IsMatch(expectedHash))
                throw new InvalidOperationException("Expected review SHA-256 is invalid");
            var raw = File.ReadAllBytes(reviewPath);
            var actualHash = Convert.ToHexStringLower(SHA256.HashData(raw));
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(actualHash), Encoding.ASCII.GetBytes(expectedHash)))
                throw new InvalidOperationException("Reviewed diff receipt SHA-256 mismatch");
        }

        CopyDirectory(src, dest);
        return new JsonObject { ["applied"] = true, ["source"] = src, ["destination"] = dest };
    }

    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Symlinks are forbidden in applied snapshot");
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: false);
        }
        foreach (var dir in Directory.EnumerateDirectories(sourceDir))
        {
            if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Symlinks are forbidden in applied snapshot");
            CopyDirectory(dir, Path.Combine(destDir, Path.GetFileName(dir)));
        }
    }
}
