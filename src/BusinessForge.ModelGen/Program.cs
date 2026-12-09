using System.Text.Json;
using BusinessForge.ModelGen.Cli;
using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.Emitters;
using BusinessForge.ModelGen.Emitters.Models;
using BusinessForge.ModelGen.Execution;
using BusinessForge.ModelGen.IR;

namespace BusinessForge.ModelGen;

internal static class ModelGenEntryPoint
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--emit-validation", var irPath])
            {
                Console.WriteLine(JsonSerializer.Serialize(
                    await BusinessValidationEmitter.EmitFromFileAsync(irPath), ArchitectureProfileCatalog.JsonOptions));
                return 0;
            }
            if (args is ["--architecture-compiler-proof", var evidence])
            {
                Console.WriteLine(JsonSerializer.Serialize(
                    ArchitectureConformanceValidator.ReadCompilerProof(evidence), ArchitectureProfileCatalog.JsonOptions));
                return 0;
            }
            if (args is ["--architecture-validate", var stageRoot, var planDigest])
            {
                var result = await ArchitectureConformanceValidator.ValidateStageAsync(stageRoot, planDigest);
                Console.WriteLine(JsonSerializer.Serialize(result, ArchitectureProfileCatalog.JsonOptions));
                return result.Outcome == GateOutcome.Passed ? 0 : 1;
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
