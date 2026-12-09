using System.Text;

namespace BusinessForge.ModelGen.Output;

internal static class GeneratedFileWriter
{
    // Preserve timestamps when regeneration produces identical content.
    internal static void WriteIfChanged(string path, string content)
    {
        if (File.Exists(path) && File.ReadAllText(path) == content) return;
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }
}
