using BusinessForge.ModelGen.Cli;
using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.Emitters.Models;

namespace BusinessForge.ModelGen;

internal static class ModelGenEntryPoint
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            await new ModelGenCommand(new ManifestCompiler(), new ModelSourceEmitter()).RunAsync(args);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"BusinessForge.ModelGen: {ex.Message}");
            return 1;
        }
    }
}
