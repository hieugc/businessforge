using System.Text.Json;
using System.Text.Json.Serialization;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.Infrastructure.ProcessExecution;
using BusinessForge.QualityGate;

if (args.Length != 5 || args[0] is not ("unit" or "integration" or "full") ||
    !Guid.TryParse(args[1], out var workspace) || workspace == Guid.Empty ||
    args[2].Length is < 1 or > 63 || !args[2].All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_') ||
    !Guid.TryParse(args[3], out var revision) || revision == Guid.Empty ||
    args[4].Length != 64 || !args[4].All(Uri.IsHexDigit) || !File.Exists("BusinessForge.Build.proj"))
{
    Console.Error.WriteLine("Run from repository root: profile workspace-guid project revision-guid manifest-sha256.");
    return 2;
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, evt) => { evt.Cancel = true; cancel.Cancel(); };
var checkout = await SuiteProcess.ProbeAsync(["git", "rev-parse", "HEAD"], cancel.Token);
var sdk = await SuiteProcess.ProbeAsync(["dotnet", "--version"], cancel.Token);
var docker = args[0] == "unit" ? (-1, "") :
    await SuiteProcess.ProbeAsync(["docker", "info", "--format", "{{.ServerVersion}}"], cancel.Token);
var browserModule = Environment.GetEnvironmentVariable("BF_SMOKE_PLAYWRIGHT_MODULE");
var browser = args[0] == "full" && Path.IsPathFullyQualified(browserModule ?? "") &&
    (Directory.Exists(browserModule) || File.Exists(browserModule));
var profile = new TestProfile(args[0], new(new(workspace, args[2]), revision, args[4].ToLowerInvariant()));
var runner = new TestProfileRunner(SuiteProcess.RunAsync);
var plan = runner.Resolve(profile, new(sdk.Output, docker.Item1 == 0, browser));
if (plan.Value is null) return 2;
var outcome = args[0] == "full" && !cancel.IsCancellationRequested && !await CleanCheckoutAsync(checkout)
    ? CheckoutBlocked(profile)
    : await runner.RunAsync(plan.Value, cancel.Token);
if (outcome.EligibleToPublish && !await CleanCheckoutAsync(checkout))
    outcome = outcome with { EligibleToPublish = false, Suites = [.. outcome.Suites, .. CheckoutBlocked(profile).Suites] };
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
Console.WriteLine(JsonSerializer.Serialize(new { gitCommit = checkout.ExitCode == 0 ? checkout.Output : null, report = outcome }, json));
if (cancel.IsCancellationRequested) return 130;
return args[0] == "full" ? (outcome.EligibleToPublish ? 0 : 1)
    : (outcome.Suites.Count == plan.Value.Suites.Count && outcome.Suites.All(s => s.Status == SuiteStatus.Passed) ? 0 : 1);


async Task<bool> CleanCheckoutAsync((int ExitCode, string Output) initial)
{
    var head = await SuiteProcess.ProbeAsync(["git", "rev-parse", "HEAD"], cancel.Token);
    var status = await SuiteProcess.ProbeAsync(["git", "status", "--porcelain", "--untracked-files=normal"], cancel.Token);
    return initial.ExitCode == 0 && head == initial && status == (0, "");
}

static GateReport CheckoutBlocked(TestProfile requested) => new(requested, false,
    [new("checkout", SuiteStatus.Blocked, null, "TEST_CLEAN_COMMIT_REQUIRED", [])]);
