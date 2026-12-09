using System.Collections.Concurrent;
using System.Text.Json;
using App.Application.Flows;
using App.Application.Flows.Runtime;

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
var expected = new Dictionary<string, JsonElement> { ["value"] = JsonSerializer.SerializeToElement("fixture") };
var normal = new Resolver("success");
var task = BusinessFlowHandlers.ExecuteAsync("suggestions", normal, expected, timeout.Token);
await normal.RightStarted.Task.WaitAsync(timeout.Token);
await normal.LeftStarted.Task.WaitAsync(timeout.Token);
await normal.RightCompleted.Task.WaitAsync(timeout.Token);
Check(normal.Writes == 0, "Write started before finishing both reads");
normal.ReleaseLeft.SetResult();
var result = await task.WaitAsync(timeout.Token);
Check(normal.Writes == 1, "Expected one write after successful read stages");
Check(result["left"]["value"].GetString() == "PureLeft" &&
      result["right"]["value"].GetString() == "PureRight", "Read results were assigned by completion order");
Check(normal.Calls.Contains("AmbientA") && normal.Calls.Contains("AmbientB"), "Ambient reads did not run");

var failing = new Resolver("failure");
await Throws<InvalidOperationException>(
    () => BusinessFlowHandlers.ExecuteAsync("suggestions", failing, expected, timeout.Token), "left deliberately failed");
Check(failing.Writes == 0 && failing.SiblingStopped.Task.IsCompleted, "Failure must cancel sibling and block write");

var cancelled = new Resolver("cancelled");
using var invocation = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
var active = BusinessFlowHandlers.ExecuteAsync("suggestions", cancelled, expected, invocation.Token);
await Task.WhenAll(cancelled.LeftStarted.Task, cancelled.RightStarted.Task).WaitAsync(timeout.Token);
invocation.Cancel();
await Throws<OperationCanceledException>(() => active, null);
Check(cancelled.Writes == 0 && cancelled.SiblingStopped.Task.IsCompleted, "Cancellation must block write");

var unresolved = new Resolver("unresolved");
await Throws<InvalidOperationException>(
    () => BusinessFlowHandlers.ExecuteAsync("suggestions", unresolved, expected, timeout.Token), "No runtime callable");
Check(unresolved.Calls.IsEmpty && unresolved.Writes == 0, "Resolve all callables before any execution");
Console.WriteLine("PASS EX-03: independent Release app executes bounded parallel reads, safe serial effects, stable results and no writes on failed/cancelled reads");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static async Task Throws<T>(Func<Task> invoke, string? matching) where T : Exception
{
    try { await invoke(); }
    catch (T error) when (matching is null || error.Message.Contains(matching, StringComparison.Ordinal)) { return; }
    throw new InvalidOperationException("Did not receive " + typeof(T).Name);
}

sealed class Resolver(string scenario) : IAsyncFlowCallableResolver
{
    private int _ambientActive, _writes;
    private readonly ConcurrentDictionary<string, bool> _readsFinished = new(StringComparer.Ordinal);
    public int Writes => Volatile.Read(ref _writes);
    public ConcurrentBag<string> Calls { get; } = [];
    public TaskCompletionSource LeftStarted { get; } = Signal();
    public TaskCompletionSource RightStarted { get; } = Signal();
    public TaskCompletionSource RightCompleted { get; } = Signal();
    public TaskCompletionSource ReleaseLeft { get; } = Signal();
    public TaskCompletionSource SiblingStopped { get; } = Signal();

    public AsyncFlowCallable? Resolve(CallableDescriptor callable)
    {
        Require(callable.Version == "1.0.0" && callable.Scope == "workspace", "Incorrect pinned callable scope/version");
        if (scenario == "unresolved" && callable.Id == "Store")
            return null;
        return async (input, cancellationToken) =>
        {
            Calls.Add(callable.Id);
            switch (callable.Id)
            {
                case "Prepare":
                    Require(input["value"].GetString() == "fixture", "Input not bound to Prepare");
                    return input;
                case "PureLeft":
                    LeftStarted.SetResult();
                    await RightStarted.Task.WaitAsync(cancellationToken);
                    if (scenario == "failure") throw new InvalidOperationException("left deliberately failed");
                    await ReleaseLeft.Task.WaitAsync(cancellationToken);
                    break;
                case "PureRight":
                    RightStarted.SetResult();
                    try
                    {
                        if (scenario != "success") await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }
                    finally { SiblingStopped.TrySetResult(); }
                    RightCompleted.SetResult();
                    break;
                case "AmbientA":
                case "AmbientB":
                    if (Interlocked.Increment(ref _ambientActive) != 1)
                        throw new InvalidOperationException("Reads sharing a DbContext overlapped");
                    try { await Task.Delay(60, cancellationToken); }
                    finally { Interlocked.Decrement(ref _ambientActive); }
                    break;
                case "Store":
                    Require(_readsFinished.Count == 4 && input["label"].GetString() == "fixture",
                        "Write ran before the join or port binding was lost");
                    Interlocked.Increment(ref _writes);
                    return new Dictionary<string, JsonElement>();
                default: throw new InvalidOperationException("Unexpected callable " + callable.Id);
            }
            _readsFinished.TryAdd(callable.Id, true);
            return new Dictionary<string, JsonElement> { ["value"] = JsonSerializer.SerializeToElement(callable.Id) };
        };
    }

    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
