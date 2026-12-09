using System.Text.Json;
using BusinessForge.ModelGen.Cli;
using BusinessForge.ModelGen.Execution;
using BusinessForge.ModelGen.IR;
using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.Emitters.Models;

namespace BusinessForge.ModelGen;

internal static class ModelGenEntryPoint
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--architecture-compiler-proof", var evidence])
            {
                Console.WriteLine(JsonSerializer.Serialize(
                    ArchitectureConformanceValidator.ReadCompilerProof(evidence), ArchitectureProfileCatalog.JsonOptions));
                return 0;
            }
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
