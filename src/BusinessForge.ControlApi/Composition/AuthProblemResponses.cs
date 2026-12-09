using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace BusinessForge.ControlApi.Composition;

internal static partial class AuthProblemResponses
{
    private static readonly PathString AuthPrefix = new("/api/auth");

    internal static void UseAuthProblemResponses(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments(AuthPrefix))
            {
                await next(context);
                return;
            }

            var response = context.Response;
            try
            {
                await next(context);
            }
            catch (BadHttpRequestException exception) when (!response.HasStarted)
            {
                response.Clear();
                response.StatusCode = exception.StatusCode;
            }
            catch (Exception exception) when (!response.HasStarted && !context.RequestAborted.IsCancellationRequested)
            {
                // Exception messages can contain user input; correlate without logging it here.
                LogFailure(app.Logger, TraceId(context), exception.GetType().Name);
                response.Clear();
                response.StatusCode = StatusCodes.Status500InternalServerError;
            }

            if (response.HasStarted || response.ContentLength is > 0 || response.ContentType is not null
                || response.StatusCode < 400 || HttpMethods.IsHead(context.Request.Method)
                || context.RequestAborted.IsCancellationRequested)
            {
                return;
            }

            await WriteProblemAsync(context);
        });
    }

    private static async Task WriteProblemAsync(HttpContext context)
    {
        var response = context.Response;
        var status = response.StatusCode;
        var code = status switch
        {
            400 or 415 or 422 => "VALIDATION_FAILED",
            401 when string.Equals(context.Request.Path.Value, "/api/auth/login", StringComparison.OrdinalIgnoreCase)
                => "INVALID_CREDENTIALS",
            401 => "UNAUTHENTICATED",
            403 => "FORBIDDEN",
            404 => "ROUTE_NOT_FOUND",
            405 => "METHOD_NOT_ALLOWED",
            429 => "RATE_LIMITED",
            502 or 503 or 504 => "SERVICE_UNAVAILABLE",
            >= 500 => "INTERNAL_ERROR",
            _ => "REQUEST_REJECTED"
        };

        var problem = new ProblemDetails { Type = "about:blank", Title = ReasonPhrases.GetReasonPhrase(status), Status = status };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = TraceId(context);
        response.ContentLength = null;
        response.Headers.CacheControl = "no-store";
        await response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json",
            cancellationToken: context.RequestAborted);
    }

    private static string TraceId(HttpContext context) => Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

    [LoggerMessage(EventId = 4101, Level = LogLevel.Error, Message = "Auth request failed: trace {TraceId}, exception {ExceptionType}")]
    private static partial void LogFailure(ILogger logger, string traceId, string exceptionType);
}
