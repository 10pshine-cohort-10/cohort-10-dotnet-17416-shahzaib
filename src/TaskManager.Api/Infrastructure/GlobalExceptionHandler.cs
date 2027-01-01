using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Services;

namespace TaskManager.Api.Infrastructure;

/// <summary>Turns every unhandled exception into an RFC 7807 response and logs it.</summary>
public class GlobalExceptionHandler(IProblemDetailsService problems, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        int status;
        string title;

        switch (exception)
        {
            case AppException app:
                status = app.StatusCode;
                title = app.Message;
                logger.LogWarning("Request rejected with {StatusCode}: {Reason}", status, app.Message);
                break;
            case BadHttpRequestException bad:
                status = bad.StatusCode;
                title = "The request could not be read.";
                logger.LogWarning(exception, "Bad request");
                break;
            default:
                status = StatusCodes.Status500InternalServerError;
                // Never send internal details to the client.
                title = "Something went wrong on our side. Please try again.";
                logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                    context.Request.Method, context.Request.Path);
                break;
        }

        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Title = title }
        });
    }
}
