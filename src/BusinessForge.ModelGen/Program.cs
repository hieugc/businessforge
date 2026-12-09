using BusinessForge.ModelGen.Cli;
using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.Emitters.Models;

try
{
    await new ModelGenCommand(new ManifestCompiler(), new ModelSourceEmitter()).RunAsync(args);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"BusinessForge.ModelGen: {ex.Message}");
    Environment.ExitCode = 1;
}
