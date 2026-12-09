using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;

namespace BusinessForge.Cli;

internal static class AtomicGenerationPublication
{
    private static readonly UTF8Encoding Utf8 = new(false);
    internal const string ReceiptPrefix = ".bf-applied-";
    internal static bool IsMetadata(string relative) =>
        relative == ".bf-project.lock" ||
        (relative.Length == ReceiptPrefix.Length + 64 + ".json".Length &&
         relative.StartsWith(ReceiptPrefix, StringComparison.Ordinal) &&
         relative.EndsWith(".json", StringComparison.Ordinal) &&
         IsDigest(relative.Substring(ReceiptPrefix.Length, 64)));
    internal static byte[] Encode(string text) => Utf8.GetBytes(text);
    internal static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    internal static bool IsDigest(string value) =>
        value.Length == 64 && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    internal static string PlanDigest(ChangeSetRef plan) => Hash(Encode(JsonSerializer.Serialize(new
    {
        plan.ProjectId, plan.BaseDigest, plan.TargetDigest, plan.OutputDirectory, plan.StagingDirectory, plan.Entries
    })));

    internal static string InventoryDigest(IEnumerable<(string Path, string Hash)> records) =>
        Hash(Encode(string.Join('\n', records.OrderBy(item => item.Path, StringComparer.Ordinal)
            .Select(item => $"{item.Path}:{item.Hash}"))));

    internal static string FilePath(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\') || relative.Contains(':') ||
            relative.Split('/').Any(part => part is "" or "." or ".."))
            throw new InvalidDataException("The generation plan contains an unsafe relative path.");
        return Path.Combine(root, relative);
    }

    internal static IEnumerable<string> ListFiles(string root)
    {
        if (!Directory.Exists(root))
        {
            if (File.Exists(root) || Path.Exists(root))
                throw new InvalidDataException("Generation root is not a directory.");
            yield break;
        }

        RejectLink(root);
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.TryPop(out var directory))
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                RejectLink(path);
                if (Directory.Exists(path))
                    stack.Push(path);
                else
                    yield return Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
            }
        }
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Generation does not follow symlinks or reparse points.");
    }

    internal static async Task<Dictionary<string, string>> ReadInventoryAsync(string root, CancellationToken ct)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var relative in ListFiles(root).Where(path => !IsMetadata(path)))
            result.Add(relative, Hash(await File.ReadAllBytesAsync(FilePath(root, relative), ct)));
        return result;
    }

    internal static async Task<ApplyResult> CommitAsync(ChangeSetRef plan, string idempotencyKey, CancellationToken ct)
    {
        var parent = Directory.GetParent(plan.OutputDirectory)?.FullName
            ?? throw new InvalidDataException("Generation target must have a parent directory.");
        Directory.CreateDirectory(parent);
        var projectName = Path.GetFileName(plan.OutputDirectory);
        var lockPath = Path.Combine(parent, $".bf-publish-{projectName}.lock");
        if (Path.Exists(lockPath)) RejectLink(lockPath);
        // Keep the lock outside the project so it remains valid during an atomic directory exchange.
        using var lease = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var file = ReceiptPrefix + Hash(Encode(idempotencyKey)) + ".json";

        var actual = await ReadInventoryAsync(plan.OutputDirectory, ct);
        var receiptPath = FilePath(plan.OutputDirectory, file);
        if (File.Exists(receiptPath))
        {
            using var receipt = JsonDocument.Parse(await File.ReadAllTextAsync(receiptPath, ct));
            return receipt.RootElement.GetProperty("changeSetId").GetString() == plan.ChangeSetId &&
                   receipt.RootElement.GetProperty("targetDigest").GetString() == plan.TargetDigest
                ? new(ApplyStatus.AlreadyApplied, plan.ChangeSetId, 0, [])
                : Conflict(plan, "IDEMPOTENCY_CONFLICT", "That key was already used for a different plan.");
        }

        if (Digest(actual) != plan.BaseDigest)
            return Conflict(plan, "FILE_DRIFT_CONFLICT", "The live source changed since this plan was reviewed.");

        var staged = await ReadInventoryAsync(plan.StagingDirectory, ct);
        foreach (var entry in plan.Entries.Where(n => n.Action is ChangeAction.Added or ChangeAction.Updated))
        {
            if (!staged.TryGetValue(entry.RelativePath, out var hash) || hash != entry.NewSha256)
                return Conflict(plan, "STAGED_FILE_DRIFT", $"Staged file '{entry.RelativePath}' is missing or changed.");
        }

        var candidate = Path.Combine(parent, $".bf-revision-{Guid.NewGuid():N}");
        Directory.CreateDirectory(candidate);
        try
        {
            foreach (var relative in ListFiles(plan.OutputDirectory))
            {
                if (relative == ".bf-project.lock") continue;
                ct.ThrowIfCancellationRequested();
                Copy(FilePath(plan.OutputDirectory, relative), FilePath(candidate, relative));
            }
            foreach (var entry in plan.Entries.Where(item => item.Action is ChangeAction.Added or ChangeAction.Updated))
            {
                ct.ThrowIfCancellationRequested();
                Copy(FilePath(plan.StagingDirectory, entry.RelativePath), FilePath(candidate, entry.RelativePath), true);
            }
            if (Digest(await ReadInventoryAsync(candidate, ct)) != plan.TargetDigest)
                return Conflict(plan, "CANDIDATE_DIGEST_MISMATCH", "The assembled revision does not match its reviewed digest.");
            if (Digest(await ReadInventoryAsync(plan.OutputDirectory, ct)) != plan.BaseDigest)
                return Conflict(plan, "FILE_DRIFT_CONFLICT", "The live source changed during staging.");

            await File.WriteAllTextAsync(FilePath(candidate, file), JsonSerializer.Serialize(new
                { changeSetId = plan.ChangeSetId, targetDigest = plan.TargetDigest }), ct);
            ct.ThrowIfCancellationRequested();
            try { Publish(candidate, plan.OutputDirectory); }
            catch (Exception error) when (error is IOException or PlatformNotSupportedException or EntryPointNotFoundException)
            {
                return Conflict(plan, "ATOMIC_PUBLISH_UNAVAILABLE",
                    "This filesystem could not atomically replace the revision. The live source was not changed.");
            }
            return new(ApplyStatus.Applied, plan.ChangeSetId, 0, []);
        }
        finally
        {
            // After a swap this name holds the old revision; cleanup never changes the live one.
            if (Directory.Exists(candidate))
            {
                try { Directory.Delete(candidate, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    internal static ApplyResult Conflict(ChangeSetRef plan, string code, string message) =>
        new(ApplyStatus.Conflict, plan.ChangeSetId, 2, [new(code, message, plan.ProjectId)]);

    private static string Digest(Dictionary<string, string> inventory) =>
        InventoryDigest(inventory.Select(entry => (entry.Key, entry.Value)));

    private static void Copy(string source, string destination, bool overwrite = false)
    {
        RejectLink(source);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite);
    }

    private static void Publish(string staged, string live)
    {
        if (!Directory.Exists(live))
        {
            Directory.Move(staged, live);
            return;
        }
        // Both paths are siblings. A two-rename fallback would expose a missing or half-published revision.
        int result;
        if (OperatingSystem.IsMacOS())
            result = RenameMac(staged, live, 2);
        else if (OperatingSystem.IsLinux())
            result = RenameLinux(-100, staged, -100, live, 2);
        else
            throw new PlatformNotSupportedException();
        if (result != 0)
            throw new IOException("Atomic directory exchange failed.", new Win32Exception(Marshal.GetLastPInvokeError()));
    }

    [DllImport("libSystem.B.dylib", EntryPoint = "renamex_np", SetLastError = true)]
    private static extern int RenameMac([MarshalAs(UnmanagedType.LPUTF8Str)] string staged,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string live, uint flags);

    [DllImport("libc", EntryPoint = "renameat2", SetLastError = true)]
    private static extern int RenameLinux(int fromDir, [MarshalAs(UnmanagedType.LPUTF8Str)] string staged,
        int toDir, [MarshalAs(UnmanagedType.LPUTF8Str)] string live, uint flags);
}
