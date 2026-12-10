namespace BusinessForge.Engine;

public static class EngineEntryPoint
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("BusinessForge.Engine: pass a command (taskctl, source-size, audit-dependencies, generate-app, mcp, ...).");
            return 2;
        }

        try
        {
            var command = args[0];
            var rest = args[1..];
            return command switch
            {
                "agent-pipeline" => Quality.AgentPipelineCli.Run(rest),
                "devops-check" => Quality.DevOpsChecks.Run(rest),
                "shell-ops" => Cli.ShellOperations.Run(rest),
                "taskctl" => await Registry.TaskRegistryCli.RunAsync(rest),
                "modelctl" => Registry.ModelRegistryCli.Run(rest),
                "source-size" => Quality.SourceSizeChecker.Run(rest),
                "fast" => Quality.FastGateRunner.Run(rest),
                "ci-scope" => Quality.ScopePlanner.RunCiScope(rest),
                "local-scope" => Quality.ScopePlanner.RunLocalScope(rest),
                "probe-template-deps" => Quality.TemplateDependencyProber.Run(rest),
                "audit-dependencies" => Quality.DependencyAuditor.Run(rest),
                "cleanroom-extract" => Quality.CleanRoomArchive.Run(rest),
                "generate-app" => Generation.ApplicationGenerator.RunCli(rest),
                "template-catalog" => Generation.TemplateCatalogGenerator.Run(rest),
                "factory-views" => Generation.TemplateCatalogGenerator.RunFactoryViews(rest),
                "export-ef-contexts" => Generation.EfContextExporter.Run(rest),
                "mcp" => Mcp.FactoryMcpServer.RunStdio(rest),
                _ => throw new ArgumentException($"Unknown BusinessForge.Engine command '{command}'.")
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"BusinessForge.Engine: {ex.Message}");
            return 1;
        }
    }
}
