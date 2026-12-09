using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using BusinessForge.ModelGen.Execution.AsyncPipeline;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class CompiledAsyncFlowTests
{
    [Fact]
    public async Task Runs_validated_manifest_in_bounded_stages_and_retains_node_order()
    {
        var plan = await CompileAsync();
        var left = Signal();
        var right = Signal();
        var rightFinished = Signal();
        var releaseLeft = Signal();
        var releaseRight = Signal();
        var otherStarted = false;
        var wrote = false;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var handlers = Handlers();
        handlers["ReadFirst"] = async (_, token) =>
        {
            left.SetResult();
            await releaseLeft.Task.WaitAsync(token);
            return Values("first");
        };
        handlers["ReadSecond"] = async (_, token) =>
        {
            right.SetResult();
            await releaseRight.Task.WaitAsync(token);
            rightFinished.SetResult();
            return Values("second");
        };
        handlers["ReadThird"] = (_, _) =>
        {
            otherStarted = true;
            Assert.True(releaseLeft.Task.IsCompleted);
            Assert.False(wrote);
            return Task.FromResult(Values("third"));
        };
        handlers["Store"] = (ports, _) =>
        {
            Assert.True(otherStarted);
            Assert.Equal("fixture", ports["label"].GetString());
            wrote = true;
            return Task.FromResult(Empty());
        };
        var running = plan.ExecuteAsync(new Resolver(handlers), Values("fixture"), limit.Token);
        await Task.WhenAll(left.Task, right.Task).WaitAsync(limit.Token);
        releaseRight.SetResult();
        await rightFinished.Task.WaitAsync(limit.Token);
        Assert.False(otherStarted);
        Assert.False(wrote);
        releaseLeft.SetResult();

        var result = await running.WaitAsync(limit.Token);
        Assert.True(wrote);
        Assert.Equal(new[] { "prepare", "left", "right", "third", "write" }, result.Keys);
        Assert.Equal("first", result["left"]["value"].GetString());
        Assert.Equal("second", result["right"]["value"].GetString());
        Assert.Equal("third", result["third"]["value"].GetString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failure_or_cancellation_in_validated_flow_stops_dependent_write(bool cancel)
    {
        var plan = await CompileAsync();
        var leftStarted = Signal();
        var rightStarted = Signal();
        var failLeft = Signal();
        var siblingStopped = Signal();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var invocation = CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
        var handlers = Handlers();
        handlers["ReadFirst"] = async (_, token) =>
        {
            leftStarted.SetResult();
            await failLeft.Task.WaitAsync(token);
            throw new InvalidOperationException("fixture failed");
        };
        handlers["ReadSecond"] = async (_, token) =>
        {
            rightStarted.SetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            finally { siblingStopped.SetResult(); }
            return Values("unexpected");
        };
        var running = plan.ExecuteAsync(new Resolver(handlers), Values("fixture"), invocation.Token);
        await Task.WhenAll(leftStarted.Task, rightStarted.Task).WaitAsync(limit.Token);
        if (cancel)
        {
            invocation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running.WaitAsync(limit.Token));
        }
        else
        {
            failLeft.SetResult();
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => running.WaitAsync(limit.Token));
            Assert.Equal("fixture failed", error.Message);
        }
        await siblingStopped.Task.WaitAsync(limit.Token);
    }

    [Fact]
    public async Task Unbound_callable_and_result_budget_stop_execution_before_dependent_write()
    {
        var plan = await CompileAsync(maxResultBytes: 3);
        var handlers = Handlers();
        handlers.Remove("Store");
        handlers["Prepare"] = (_, _) => throw new InvalidOperationException("Handler should not start");
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            plan.ExecuteAsync(new Resolver(handlers), Values("fixture")));
        Assert.Contains("Store@1.0.0", missing.Message);
        var budget = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            plan.ExecuteAsync(new Resolver(Handlers()), Values("fixture")));
        Assert.Contains("result budget", budget.Message);
    }

    [Fact]
    public async Task Wrong_scalar_input_or_output_never_reaches_the_dependent_write()
    {
        var plan = await CompileAsync();
        var handlers = Handlers();
        var invalidValue = new Dictionary<string, JsonElement> { ["value"] = JsonSerializer.SerializeToElement(17) };
        handlers["Prepare"] = (_, _) => throw new InvalidOperationException("Unexpected handler call");
        IAsyncFlowCallableResolver resolver = new Resolver(handlers);

        var inputError = await Assert.ThrowsAsync<InvalidOperationException>(() => plan.ExecuteAsync(resolver, invalidValue));
        Assert.Contains("Flow input contract", inputError.Message);

        handlers["Prepare"] = (_, _) => Task.FromResult<IReadOnlyDictionary<string, JsonElement>>(invalidValue);
        var outputError = await Assert.ThrowsAsync<InvalidOperationException>(() => plan.ExecuteAsync(resolver, Values("fixture")));
        Assert.Contains("invalid output ports for node prepare", outputError.Message);
    }

    [Fact]
    public async Task Handler_emitted_from_the_bound_manifest_builds_and_cancels_sibling_reads()
    {
        var plan = await CompileAsync();
        var directory = Directory.CreateTempSubdirectory("bf-ex03-handler-");
        try
        {
            var project = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
                new XElement("PropertyGroup", new XElement("TargetFramework", "net10.0"),
                    new XElement("OutputType", "Exe"), new XElement("ImplicitUsings", "enable"),
                    new XElement("Nullable", "enable")),
                new XElement("ItemGroup", new XElement("Reference", new XAttribute("Include", "BusinessForge.ModelGen"),
                    new XElement("HintPath", typeof(CompiledAsyncFlow).Assembly.Location))));
            project.Save(Path.Combine(directory.FullName, "Probe.csproj"));
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "Program.cs"), """
                var executor = new Probe();
                try
                {
                    await new GeneratedHandler(executor).RunAsync(default);
                    return 1;
                }
                catch (InvalidOperationException error) when (error.Message == "left failed")
                {
                    return executor.Cancelled && !executor.Wrote ? 0 : 2;
                }

                sealed class Probe : IAsyncExecutionNodeExecutor
                {
                    public bool Cancelled { get; private set; }
                    public bool Wrote { get; private set; }

                    public async Task<object?> ExecuteAsync(string id, IReadOnlyDictionary<string, object?> inputs,
                        CancellationToken token)
                    {
                        if (id == "left") throw new InvalidOperationException("left failed");
                        if (id == "right")
                        {
                            try { await Task.Delay(Timeout.Infinite, token); }
                            catch (OperationCanceledException) when (token.IsCancellationRequested) { Cancelled = true; throw; }
                        }
                        if (id == "write") Wrote = true;
                        return id;
                    }
                }
                """);
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "GeneratedHandler.cs"), """
                sealed class GeneratedHandler(IAsyncExecutionNodeExecutor executor)
                {
                    private readonly IAsyncExecutionNodeExecutor _executor = executor;
                """ + "\n" + plan.EmitAwaitedHandler("Run") + "}\n");

            using var process = Process.Start(new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = directory.FullName, RedirectStandardOutput = true, RedirectStandardError = true,
                ArgumentList = { "run", "--configuration", "Release", "-p:UseSharedCompilation=false" },
                Environment = { ["MSBUILDDISABLENODEREUSE"] = "1" }
            })!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                throw;
            }
            Assert.True(process.ExitCode == 0, $"Probe exited {process.ExitCode}: {await stdout}\n{await stderr}");
        }
        finally { directory.Delete(recursive: true); }
    }

    private static Dictionary<string, AsyncFlowCallable> Handlers() => new(StringComparer.Ordinal)
    {
        ["Prepare"] = (ports, _) => Task.FromResult(ports),
        ["ReadFirst"] = (_, _) => Task.FromResult(Values("first")),
        ["ReadSecond"] = (_, _) => Task.FromResult(Values("second")),
        ["ReadThird"] = (_, _) => Task.FromResult(Values("third")),
        ["Store"] = (_, _) => throw new InvalidOperationException("Dependent write started")
    };

    private static async Task<CompiledAsyncFlow> CompileAsync(int maxResultBytes = 1000)
    {
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(repo.FullName, "BusinessForge.Build.proj"))) repo = repo.Parent!;
        var input = Directory.CreateTempSubdirectory("bf-ex03-");
        try
        {
            var manifest = JsonNode.Parse("""
                {"schemaVersion":"1.0","project":"library","entities":[{"name":"Book","fields":[
                  {"name":"Id","type":"uuid","required":true}]}],"businessFlows":[{
                  "id":"suggestions","version":"1.1","inputs":[{"id":"value","type":"string"}],
                  "nodes":[{"id":"entry","operator":"start"},
                    {"id":"prepare","operator":"executeMethod","callable":{"id":"Prepare","version":"1.0.0"},
                      "bindings":[{"input":"value","port":"value"}]},
                    {"id":"fork","operator":"parallel","join":"join"},
                    {"id":"left","operator":"executeMethod","callable":{"id":"ReadFirst","version":"1.0.0"}},
                    {"id":"right","operator":"executeMethod","callable":{"id":"ReadSecond","version":"1.0.0"}},
                    {"id":"third","operator":"executeMethod","callable":{"id":"ReadThird","version":"1.0.0"}},
                    {"id":"join","operator":"join"},
                    {"id":"write","operator":"executeMethod","callable":{"id":"Store","version":"1.0.0"},
                      "bindings":[{"input":"label","node":"prepare","port":"value"}]},
                    {"id":"end","operator":"end"}],
                  "edges":[{"id":"a","from":"entry","to":"prepare","branch":"next"},
                    {"id":"b","from":"prepare","to":"fork","branch":"next"},
                    {"id":"c","from":"fork","to":"left","branch":"parallel"},
                    {"id":"d","from":"fork","to":"right","branch":"parallel"},
                    {"id":"e","from":"fork","to":"third","branch":"parallel"},
                    {"id":"f","from":"left","to":"join","branch":"next"},
                    {"id":"g","from":"right","to":"join","branch":"next"},
                    {"id":"h","from":"third","to":"join","branch":"next"},
                    {"id":"i","from":"join","to":"write","branch":"next"},
                    {"id":"j","from":"write","to":"end","branch":"next"}]}]}
                """)!;
            var methods = new JsonArray();
            foreach (var id in Handlers().Keys)
            {
                methods.Add(JsonSerializer.SerializeToNode(new
                {
                    id, version = "1.0.0", isAsync = true, sideEffect = id == "Store" ? "write" : "pure",
                    scope = "workspace", implementation = "custom", handlerKey = "methods." + id,
                    sourcePath = "Custom/" + id + ".cs",
                    input = id == "Prepare" ? new[] { Port("value") } : id == "Store" ? [Port("label")] : [],
                    output = id == "Store" ? null : Port("value")
                }, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }));
            }
            manifest["methods"] = methods;
            await File.WriteAllTextAsync(Path.Combine(input.FullName, "library.json"), manifest.ToJsonString());
            return await AsyncFlowCompiler.CompileAsync(input.FullName,
                Path.Combine(repo.FullName, "business/schema/project-manifest-v1.schema.json"),
                "library", "suggestions", maxDegree: 2, maxResultBytes: maxResultBytes);
        }
        finally { input.Delete(recursive: true); }
    }

    private static object Port(string id) => new { id, name = id, typeRef = "string", required = true };
    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static IReadOnlyDictionary<string, JsonElement> Values(string value) =>
        new Dictionary<string, JsonElement> { ["value"] = JsonSerializer.SerializeToElement(value) };
    private static IReadOnlyDictionary<string, JsonElement> Empty() => new Dictionary<string, JsonElement>();

    private sealed class Resolver(IReadOnlyDictionary<string, AsyncFlowCallable> handlers) : IAsyncFlowCallableResolver
    {
        public AsyncFlowCallable? Resolve(CallableDescriptor callable)
        {
            Assert.Equal("1.0.0", callable.Version);
            Assert.Equal("workspace", callable.Scope);
            return handlers.GetValueOrDefault(callable.Id);
        }
    }
}
