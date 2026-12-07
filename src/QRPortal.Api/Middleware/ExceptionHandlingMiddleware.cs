using Microsoft.AspNetCore.Mvc;
using QRPortal.Api.Exceptions;

namespace QRPortal.Api.Middleware;

/// <summary>
/// Single place where unhandled exceptions become RFC 7807 ProblemDetails responses.
/// AppException messages are shown to clients; anything else is logged in full and masked as a generic 500.
/// </summary>
public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment env)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499; // client closed request
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted) throw;

            var (status, title, detail) = ex is AppException app
                ? (app.StatusCode, "Request failed", app.Message)
                // two people changed the same record at once (e.g. a primary customer and an administrator reviewing one registration)
                : ex is Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException
                ? (StatusCodes.Status409Conflict, "Request failed", "Someone else changed this record at the same time. Reload the page and try again.")
                : (StatusCodes.Status500InternalServerError, "Internal server error",
                   env.IsDevelopment() ? ex.Message : "An unexpected error occurred.");

            if (status >= 500) logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            else logger.LogWarning("Handled {Type} on {Method} {Path}: {Message}", ex.GetType().Name, context.Request.Method, context.Request.Path, ex.Message);

            var problem = new ProblemDetails { Status = status, Title = title, Detail = detail, Instance = context.Request.Path };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            if (ex is FieldException field)
                problem.Extensions["errors"] = new Dictionary<string, string[]> { [field.Field] = [field.Message] };

            context.Response.Clear();
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
        }
    }
}
