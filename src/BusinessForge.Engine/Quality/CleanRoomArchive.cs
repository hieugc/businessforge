using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BusinessForge.Engine.Quality;

internal static class CleanRoomArchive
{
    private const int MaxEntries = 10_000;
    private const int MaxPathClaims = 40_000;
    private const int MaxPathBytes = 1024;
    private const int MaxPathDepth = 32;
    private const int MaxCentralDirectoryBytes = 16 * 1024 * 1024;
    private const long MaxExpandedBytes = 128L * 1024 * 1024;
    private const long MaxArchiveBytes = 256L * 1024 * 1024;
    private const UnixFileMode PrivateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    internal sealed record ExtractionReceipt(string Status, string Sha256, long ArchiveBytes, long ExpandedBytes, int FileCount);
    private sealed record ExtractionEntry(ZipArchiveEntry Entry, string Path, bool Directory);
    private sealed record PathClaim(string Spelling, bool Directory, bool Explicit);

    internal static int Run(string[] args)
    {
        if (args is not [var archive, var digest, var size, var output] ||
            !long.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var bytes))
        {
            throw new ArgumentException(
                "Usage: cleanroom-extract <archive> <expectedSha256> <expectedSizeBytes> <newOutputDir>");
        }

        var receipt = Extract(archive, digest, bytes, output);
        Console.WriteLine(JsonSerializer.Serialize(receipt, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        return 0;
    }

    internal static ExtractionReceipt Extract(string archivePath, string expectedSha256, long expectedSizeBytes, string outputPath)
    {
        if (expectedSha256.Length != 64 || !expectedSha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Expected SHA-256 must contain 64 hexadecimal digits.");
        if (expectedSizeBytes is <= 0 or > MaxArchiveBytes)
            throw new ArgumentException("Expected archive size is outside clean-room limits.");

        var destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputPath));
        var parent = Path.GetDirectoryName(destination);
        if (parent is null || !Directory.Exists(parent))
            throw new IOException("Clean-room destination needs an existing parent directory.");
        RequireAbsent(destination);

        using var input = File.OpenRead(archivePath);
        if (input.Length != expectedSizeBytes)
            throw new InvalidDataException("Archive size does not match pinned metadata.");

        var staging = Path.Combine(parent, $".bf-cleanroom-{Guid.NewGuid():N}");
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(staging);
        else
            Directory.CreateDirectory(staging, PrivateDirectory);
        try
        {
            var source = Path.Combine(staging, "source");
            using var snapshot = new FileStream(Path.Combine(staging, "candidate.zip"),
                FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            // Hash and extract the private snapshot so changes to the supplied path cannot mix candidates.
            CopyExactly(input, snapshot, expectedSizeBytes);
            snapshot.Position = 0;
            var actualSha256 = Convert.ToHexStringLower(SHA256.HashData(snapshot));
            if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Archive SHA-256 does not match pinned metadata.");

            CheckCentralDirectoryBounds(snapshot);
            snapshot.Position = 0;
            using var zip = new ZipArchive(snapshot, ZipArchiveMode.Read, leaveOpen: true);
            var plan = PlanExtraction(zip);
            Directory.CreateDirectory(source);
            foreach (var entry in plan)
                ExtractEntry(entry, source);

            RequireAbsent(destination);
            Directory.Move(source, destination);
            return new ExtractionReceipt("ZipExtracted", actualSha256, expectedSizeBytes,
                plan.Sum(entry => entry.Entry.Length), plan.Count(entry => !entry.Directory));
        }
        finally
        {
            Directory.Delete(staging, recursive: true);
        }
    }

    private static void CheckCentralDirectoryBounds(FileStream snapshot)
    {
        // The worker emits standard single-disk ZIPs without archive comments. Bound the
        // directory before ZipArchive materializes entries, using the PKWARE record layout.
        Span<byte> footer = stackalloc byte[22];
        if (snapshot.Length < footer.Length)
            throw new InvalidDataException("Archive has no ZIP directory.");
        snapshot.Seek(-footer.Length, SeekOrigin.End);
        snapshot.ReadExactly(footer);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(footer[10..]);
        var directoryBytes = BinaryPrimitives.ReadUInt32LittleEndian(footer[12..]);
        var directoryOffset = BinaryPrimitives.ReadUInt32LittleEndian(footer[16..]);
        var end = snapshot.Length - footer.Length;
        if (BinaryPrimitives.ReadUInt32LittleEndian(footer) != 0x06054b50 ||
            BinaryPrimitives.ReadUInt32LittleEndian(footer[4..]) != 0 ||
            BinaryPrimitives.ReadUInt16LittleEndian(footer[8..]) != count ||
            BinaryPrimitives.ReadUInt16LittleEndian(footer[20..]) != 0 ||
            count is 0 or > MaxEntries || directoryBytes > MaxCentralDirectoryBytes ||
            (long)directoryOffset + directoryBytes != end)
            throw new InvalidDataException("Archive has unsupported or oversized ZIP directory metadata.");

        snapshot.Position = directoryOffset;
        Span<byte> entry = stackalloc byte[46];
        for (var index = 0; index < count; index++)
        {
            if (end - snapshot.Position < entry.Length)
                throw new InvalidDataException("ZIP directory entry is truncated.");
            snapshot.ReadExactly(entry);
            var nameBytes = BinaryPrimitives.ReadUInt16LittleEndian(entry[28..]);
            var tailBytes = nameBytes + BinaryPrimitives.ReadUInt16LittleEndian(entry[30..]) +
                BinaryPrimitives.ReadUInt16LittleEndian(entry[32..]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(entry) != 0x02014b50 ||
                nameBytes is 0 or > MaxPathBytes || tailBytes > end - snapshot.Position)
                throw new InvalidDataException("ZIP directory entry has invalid or oversized metadata.");
            snapshot.Seek(tailBytes, SeekOrigin.Current);
        }
        if (snapshot.Position != end)
            throw new InvalidDataException("ZIP directory does not match the declared entry count.");
    }

    private static List<ExtractionEntry> PlanExtraction(ZipArchive zip)
    {
        if (zip.Entries.Count is 0 or > MaxEntries)
            throw new InvalidDataException("Archive entry count is outside clean-room limits.");

        var entries = new List<ExtractionEntry>(zip.Entries.Count);
        var paths = new Dictionary<string, PathClaim>(StringComparer.OrdinalIgnoreCase);
        long expandedBytes = 0;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName;
            var directory = name.EndsWith('/');
            ValidateAttributes(entry, directory);
            var path = directory ? name[..^1] : name;
            var segments = path.Split('/');
            if (segments.Length > MaxPathDepth || segments.Any(segment => !IsPortableSegment(segment)))
                throw new InvalidDataException("Archive contains a non-portable entry path.");
            ReservePath(paths, segments, directory);
            if (entry.Length < 0 || entry.Length > MaxExpandedBytes - expandedBytes)
                throw new InvalidDataException("Archive expanded size exceeds clean-room limits.");
            expandedBytes += entry.Length;
            entries.Add(new ExtractionEntry(entry, path, directory));
        }
        if (entries.All(entry => entry.Directory))
            throw new InvalidDataException("Archive has no source files.");
        return entries;
    }

    private static void ValidateAttributes(ZipArchiveEntry entry, bool directory)
    {
        const int unixTypeMask = 0xf000;
        const int unixDirectory = 0x4000;
        const int unixFile = 0x8000;
        var type = (entry.ExternalAttributes >> 16) & unixTypeMask;
        var dosDirectory = (entry.ExternalAttributes & (int)FileAttributes.Directory) != 0;
        if ((entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
            (type != 0 && type != (directory ? unixDirectory : unixFile)) ||
            (dosDirectory && !directory) || (directory && entry.Length != 0))
        {
            throw new InvalidDataException("Archive contains a link, special file, or invalid directory entry.");
        }
    }

    private static bool IsPortableSegment(string segment)
    {
        if (segment.Length == 0 || segment.EndsWith('.') || segment.EndsWith(' ') ||
            segment.Any(c => char.IsControl(c) || c is '\\' or ':' or '<' or '>' or '|' or '"' or '?' or '*'))
            return false;
        var stem = segment.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$")
            return false;
        return stem.Length != 4 || !(stem.StartsWith("COM", StringComparison.Ordinal) ||
            stem.StartsWith("LPT", StringComparison.Ordinal)) || !"123456789¹²³".Contains(stem[3]);
    }

    private static void ReservePath(Dictionary<string, PathClaim> paths, string[] segments, bool directory)
    {
        var path = "";
        for (var index = 0; index < segments.Length; index++)
        {
            var leaf = index == segments.Length - 1;
            path = index == 0 ? segments[0] : $"{path}/{segments[index]}";
            var key = path.Normalize(NormalizationForm.FormC);
            var current = new PathClaim(path, !leaf || directory, leaf);
            if (paths.TryGetValue(key, out var previous))
            {
                if (previous.Spelling != path || !previous.Directory || !current.Directory ||
                    (previous.Explicit && current.Explicit))
                    throw new InvalidDataException("Archive contains conflicting or duplicate entry paths.");
                if (!leaf)
                    continue;
            }
            else if (paths.Count >= MaxPathClaims)
            {
                throw new InvalidDataException("Archive file and directory count exceeds clean-room limits.");
            }
            paths[key] = current;
        }
    }

    private static void ExtractEntry(ExtractionEntry entry, string root)
    {
        var path = Path.Combine(root, entry.Path.Replace('/', Path.DirectorySeparatorChar));
        if (entry.Directory)
        {
            Directory.CreateDirectory(path);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var content = entry.Entry.Open();
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        CopyExactly(content, output, entry.Entry.Length);
    }

    private static void RequireAbsent(string path)
    {
        if (Directory.Exists(path) || File.Exists(path) || new FileInfo(path).LinkTarget is not null)
            throw new IOException("Clean-room destination already exists.");
    }

    private static void CopyExactly(Stream source, Stream destination, long bytes)
    {
        Span<byte> buffer = stackalloc byte[8192];
        while (bytes > 0)
        {
            var read = source.Read(buffer[..(int)Math.Min(buffer.Length, bytes)]);
            if (read == 0)
                throw new InvalidDataException("Archive content is shorter than its declared length.");
            destination.Write(buffer[..read]);
            bytes -= read;
        }
        if (source.ReadByte() >= 0)
            throw new InvalidDataException("Archive content exceeds its declared length.");
    }
}
