using BusinessForge.ModelGen.Cli;

namespace BusinessForge.ModelGen;

internal static class ModelGenEntryPoint
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            return await ModelGenCli.RunAsync(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"BusinessForge.ModelGen: {ex.Message}");
            return 1;
        }
    }
}
