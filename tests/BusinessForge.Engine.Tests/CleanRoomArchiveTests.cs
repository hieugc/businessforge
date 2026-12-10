using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class CleanRoomArchiveTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("bf-zip-test-");
    private string Output => Path.Combine(root.FullName, "extracted");

    [Fact]
    public async Task ExtractsPinnedSourceAndPreservesBytes()
    {
        var archive = CreateZip(("app/Program.cs", "// entry\n"), ("README.md", "Library\n"));

        Assert.Equal(0, await Run(archive));
        Assert.Equal("// entry\n", File.ReadAllText(Path.Combine(Output, "app", "Program.cs")));
        Assert.Equal("Library\n", File.ReadAllText(Path.Combine(Output, "README.md")));
        Assert.Equal([Output], Directory.GetDirectories(root.FullName));
    }

    [Fact]
    public async Task RejectsIncorrectHashAndSizeBeforePublication()
    {
        var archive = CreateZip(("README.md", "Library"));

        Assert.NotEqual(0, await Run(archive, digest: new string('0', 64)));
        Assert.NotEqual(0, await Run(archive, size: "1"));
        Assert.NotEqual(0, await Run(archive, digest: "unknown"));
        Assert.NotEqual(0, await Run(archive, size: "-1"));
        Assert.Empty(Directory.GetDirectories(root.FullName));
    }

    [Theory]
    [InlineData("app/source", "app/source")]
    [InlineData("app/source", "APP/alternate")]
    [InlineData("app/source", "app/SOURCE")]
    [InlineData("folder", "folder/file")]
    [InlineData("folder/file", "folder")]
    [InlineData("Good.cs", "../outside")]
    [InlineData("Good.cs", "other\\file")]
    [InlineData("Good.cs", "other/AUX.txt")]
    [InlineData("Good.cs", "other/file.")]
    [InlineData("café/file", "cafe\u0301/other")]
    public async Task RejectsAmbiguousPathsWithoutPublishing(string first, string second)
    {
        var archive = CreateZip((first, "first"), (second, "second"));

        Assert.NotEqual(0, await Run(archive));
        Assert.Empty(Directory.GetDirectories(root.FullName));
        Assert.False(File.Exists(Path.Combine(root.FullName, "outside")));
    }

    [Theory]
    [InlineData(unchecked((int)0xA1FF0000))]
    [InlineData(0x400)]
    [InlineData(0x40000000)]
    public async Task RejectsLinkAndSpecialEntryAttributes(int attributes)
    {
        var archive = CreateZip(("app/file", "text"));
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Update))
            zip.Entries[0].ExternalAttributes = attributes;

        Assert.NotEqual(0, await Run(archive));
        Assert.Empty(Directory.GetDirectories(root.FullName));
    }

    [Fact]
    public async Task RejectsExistingDestinationWithoutReplacingIt()
    {
        var archive = CreateZip(("README.md", "new"));
        Directory.CreateDirectory(Output);
        var existing = Path.Combine(Output, "README.md");
        File.WriteAllText(existing, "original");

        Assert.NotEqual(0, await Run(archive));
        Assert.Equal("original", File.ReadAllText(existing));
    }

    [Fact]
    public async Task RejectsTruncatedArchiveAndExcessEntryCount()
    {
        var archive = CreateZip(("README.md", "text"));
        using (var stream = File.OpenWrite(archive))
            stream.SetLength(stream.Length - 10);
        Assert.NotEqual(0, await Run(archive));

        File.Delete(archive);
        archive = CreateZip(Enumerable.Range(0, 10_001).Select(i => ($"file-{i}", "")).ToArray());
        Assert.NotEqual(0, await Run(archive));
        Assert.Empty(Directory.GetDirectories(root.FullName));
    }

    [Fact]
    public async Task RejectsOverdeepPathBeforePublication()
    {
        var path = string.Join('/', Enumerable.Repeat("segment", 32).Append("source.cs"));
        var archive = CreateZip((path, "source"));

        Assert.NotEqual(0, await Run(archive));
        Assert.Empty(Directory.GetDirectories(root.FullName));
    }

    [Fact]
    public async Task RejectsExcessImplicitDirectories()
    {
        var files = Enumerable.Range(0, 1300).Select(i =>
            ($"group{i}/{string.Join('/', Enumerable.Repeat("d", 30))}/file", "")).ToArray();
        var archive = CreateZip(files);

        Assert.NotEqual(0, await Run(archive));
        Assert.Empty(Directory.GetDirectories(root.FullName));
    }

    [Fact]
    public async Task RejectsExcessExpandedBytes()
    {
        var archive = Path.Combine(root.FullName, "candidate.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        using (var entry = zip.CreateEntry("large.cs", CompressionLevel.Fastest).Open())
        {
            var buffer = new byte[1024 * 1024];
            for (var i = 0; i < 128; i++)
                entry.Write(buffer);
            entry.WriteByte(1);
        }

        Assert.NotEqual(0, await Run(archive));
        Assert.Empty(Directory.GetDirectories(root.FullName));
    }

    private string CreateZip(params (string Name, string Content)[] files)
    {
        var path = Path.Combine(root.FullName, "candidate.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, content) in files)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(Encoding.UTF8.GetBytes(content));
        }
        return path;
    }

    private Task<int> Run(string archive, string? digest = null, string? size = null)
    {
        digest ??= Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(archive)));
        size ??= new FileInfo(archive).Length.ToString(CultureInfo.InvariantCulture);
        return EngineEntryPoint.Main(["cleanroom-extract", archive, digest, size, Output]);
    }

    public void Dispose() => root.Delete(recursive: true);
}
