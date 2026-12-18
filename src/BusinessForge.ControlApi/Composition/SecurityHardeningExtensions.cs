using System.Collections.Concurrent;
using System.Threading.RateLimiting;
using BusinessForge.ControlApi.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BusinessForge.ControlApi.Composition;

public static class SecurityHardeningExtensions
{
    private static readonly ConcurrentDictionary<string, (DateTimeOffset WindowStart, int Count)> DynamicCounters = new(StringComparer.Ordinal);

    public static IServiceCollection AddControlApiSecurityHardening(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var permitLimit = Math.Max(1, configuration.GetValue<int?>("Security:RateLimitPerMinute") ?? 600);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var workspace = context.User.FindFirst("workspace_id")?.Value
                    ?? context.Connection.RemoteIpAddress?.ToString()
                    ?? "anonymous";
                return RateLimitPartition.GetFixedWindowLimiter(
                    workspace,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    });
            });
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Rate limit exceeded",
                    Detail = "Too many requests for this workspace window.",
                    Extensions = { ["code"] = "RateLimitExceeded" },
                }, cancellationToken);
            };
        });

        return services;
    }

    public static WebApplication UseControlApiSecurityHardening(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
            context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
            context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");

            var pgStore = context.RequestServices.GetService<ControlApiAdminPostgresStore>();
            var wsClaim = context.User.FindFirst("workspace_id")?.Value;
            if (pgStore is not null && Guid.TryParse(wsClaim, out var wsId))
            {
                var dynamicLimit = int.MaxValue;
                var requestPath = context.Request.Path.Value ?? string.Empty;
                try
                {
                    dynamicLimit = await pgStore.GetEffectiveRateLimitPerMinuteAsync(wsId, requestPath, int.MaxValue, context.RequestAborted);
                }
                catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException)
                {
                    // Allow degraded/health endpoints to report DB unavailability instead of failing in rate-limit lookup.
                }
                if (dynamicLimit < int.MaxValue)
                {
                    var key = $"{wsId:D}:{requestPath}";
                    var now = DateTimeOffset.UtcNow;
                    var entry = DynamicCounters.AddOrUpdate(
                        key,
                        _ => (now, 1),
                        (_, existing) => (now - existing.WindowStart) >= TimeSpan.FromMinutes(1)
                            ? (now, 1)
                            : (existing.WindowStart, existing.Count + 1));
                    if (entry.Count > dynamicLimit)
                    {
                        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                        context.Response.Headers.RetryAfter = "60";
                        await context.Response.WriteAsJsonAsync(new ProblemDetails
                        {
                            Status = StatusCodes.Status429TooManyRequests,
                            Title = "Workspace policy rate limit exceeded",
                            Detail = $"Exceeded ToolPermissionPolicy limit ({dynamicLimit}/min).",
                            Extensions = { ["code"] = "RateLimitExceeded" },
                        }, context.RequestAborted);
                        return;
                    }
                }
            }
            await next();
        });
        app.UseRateLimiter();
        return app;
    }
}
