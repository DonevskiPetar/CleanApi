using CleanApi.Application.Abstractions.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CleanApi.Api.ExceptionHandling;

/// <summary>
/// Turns unhandled exceptions into RFC 9457 problem details. Expected failures never get here: handlers return
/// them as a <c>Result</c>. What remains:
/// <list type="bullet">
/// <item>persistence conflicts a handler did not translate → 409 (a safety net, not the normal path);</item>
/// <item>the client went away → 499, logged as information instead of an error;</item>
/// <item>everything else → logged, generic 500 without details.</item>
/// </list>
/// </summary>
internal sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const int StatusClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            LogRequestAborted(logger, httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = StatusClientClosedRequest;
            return true;
        }

        ProblemDetails problemDetails;

        if (exception is UniqueConstraintViolationException or ConcurrencyConflictException)
        {
            LogUnhandledConflict(logger, exception);

            problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "The change conflicts with the current state of the resource.",
            };
        }
        else
        {
            LogUnhandledException(logger, exception);

            problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
            };
        }

        httpContext.Response.StatusCode = problemDetails.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception,
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Persistence conflict not handled by its handler")]
    private static partial void LogUnhandledConflict(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Request {Method} {Path} was aborted by the client")]
    private static partial void LogRequestAborted(ILogger logger, string method, PathString path);
}
