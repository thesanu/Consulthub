using ConsultHub.Shared.Errors;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace ConsultHub.Shared.Http;

/// <summary>Turns exceptions into RFC 7807 problem responses with a stable "code" extension.</summary>
internal sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetails) : IExceptionHandler
{
    private sealed record Mapped(int Status, string Code, string Title, string? Detail);

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        // Client went away: nothing to write.
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499;
            return true;
        }

        var mapped = exception switch
        {
            AppException app => new Mapped(app.StatusCode, app.Code, app.Message, null),
            BadHttpRequestException bad => new Mapped(StatusCodes.Status400BadRequest, "bad_request", "The request was invalid.", bad.Message),
            _ => new Mapped(StatusCodes.Status500InternalServerError, "internal_error", "An unexpected error occurred.", null)
        };

        if (mapped.Status >= 500)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            logger.LogWarning("Request failed with {Status} {Code}: {Message}", mapped.Status, mapped.Code, exception.Message);

        context.Response.StatusCode = mapped.Status;

        var problem = new ProblemDetails
        {
            Status = mapped.Status,
            Title = mapped.Title,
            Detail = mapped.Detail
        };
        problem.Extensions["code"] = mapped.Code;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
