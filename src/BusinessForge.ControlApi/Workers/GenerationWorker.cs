using System.Diagnostics;
using System.Text;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;

namespace BusinessForge.ControlApi.Workers;

public sealed record GenerationWorkerOptions(TimeSpan PollInterval, TimeSpan LeaseRenewInterval)
{
    public static GenerationWorkerOptions Default { get; } = new(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
}

public interface IGenerationExecutor
{
    Task<IReadOnlyCollection<GenerationArtifactInput>> GenerateAsync(GenerationJob job, CancellationToken cancellationToken);
}

public sealed class PinnedManifestGenerationExecutor(GenerationArtifactStore artifactStore) : IGenerationExecutor
{
    public async Task<IReadOnlyCollection<GenerationArtifactInput>> GenerateAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        PinnedGenerationOptions.ValidateForExecution(job, PinnedGenerationOptions.ManifestOnly);
        var content = Encoding.UTF8.GetBytes(job.ManifestSnapshot);
        var artifact = await artifactStore.WriteAsync(
            job.WorkspaceId, job.Id, "manifest", "manifest.json", new MemoryStream(content), cancellationToken);
        return [artifact];
    }
}

public sealed class GenerationWorker(
    IServiceScopeFactory scopeFactory,
    IGenerationExecutor executor,
    ILogger<GenerationWorker> logger,
    GenerationWorkerOptions? options = null) : BackgroundService
{
    public static readonly ActivitySource ActivitySource = new("BusinessForge.GenerationWorker");
    private readonly GenerationWorkerOptions _options = options ?? GenerationWorkerOptions.Default;
    private readonly string _workerId = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var registry = scope.ServiceProvider.GetRequiredService<GenerationJobRegistry>();
                var job = await registry.ClaimNextAsync(_workerId, stoppingToken);
                if (job is null)
                {
                    await Task.Delay(_options.PollInterval, stoppingToken);
                    continue;
                }
                await ProcessAsync(registry, job, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError("Generation worker poll failed with {FailureCode}", exception.GetType().Name);
                await Task.Delay(_options.PollInterval, stoppingToken);
            }
        }
    }

    private async Task ProcessAsync(GenerationJobRegistry registry, GenerationJob job, CancellationToken stoppingToken)
    {
        using var activity = StartJobActivity(job);
        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["JobId"] = job.Id,
            ["WorkspaceId"] = job.WorkspaceId,
            ["Attempt"] = job.AttemptCount
        });
        using var workCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var renewCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var renewTask = RenewLeaseAsync(job, workCancellation, renewCancellation.Token);
        try
        {
            var artifacts = await executor.GenerateAsync(job, workCancellation.Token);
            if (stoppingToken.IsCancellationRequested)
                throw new OperationCanceledException(stoppingToken);
            if (workCancellation.IsCancellationRequested)
                throw new InvalidOperationException("Generation lease ownership was lost.");
            await registry.CompleteAsync(job.Id, _workerId, job.AttemptCount, artifacts, stoppingToken);
            logger.LogInformation("Generation job completed");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Generation job interrupted during shutdown; lease will expire for recovery");
        }
        catch (OperationCanceledException) when (workCancellation.IsCancellationRequested)
        {
            logger.LogWarning("Generation stopped after losing its lease");
        }
        catch (Exception exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            logger.LogWarning("Generation job failed with {FailureCode}: {Message}", exception.GetType().Name, exception.Message);
            await registry.FailAsync(job.Id, _workerId, job.AttemptCount, exception.GetType().Name, string.Empty, CancellationToken.None);
        }
        finally
        {
            renewCancellation.Cancel();
            try { await renewTask; }
            catch (OperationCanceledException) { }
        }
    }

    public static Activity? StartJobActivity(GenerationJob job)
    {
        var activity = ActivitySource.StartActivity("generation.process", ActivityKind.Consumer);
        activity?.SetTag("generation.job_id", job.Id.ToString("D"));
        activity?.SetTag("generation.workspace_id", job.WorkspaceId.ToString("D"));
        activity?.SetTag("generation.attempt", job.AttemptCount);
        return activity;
    }

    private async Task RenewLeaseAsync(GenerationJob job, CancellationTokenSource workCancellation, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_options.LeaseRenewInterval);
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var registry = scope.ServiceProvider.GetRequiredService<GenerationJobRegistry>();
            if (!await registry.RenewLeaseAsync(job.Id, _workerId, job.AttemptCount, cancellationToken))
            {
                logger.LogWarning("Generation lease ownership was lost");
                await workCancellation.CancelAsync();
                return;
            }
        }
    }
}
