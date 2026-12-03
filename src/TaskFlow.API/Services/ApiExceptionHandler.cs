using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace TaskFlow.API.Services;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var status = exception switch
        {
            ServiceException e => e.StatusCode,
            DbUpdateConcurrencyException => 409,
            _ => 500
        };
        if (status == 500) logger.LogError(exception, "Unexpected error for {Method} {Path}",
            context.Request.Method, context.Request.Path);
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = status switch { 400 => "Invalid request", 404 => "Not found", 409 => "Conflict", _ => "Internal server error" },
            Detail = exception is ServiceException business ? business.Message :
                status == 409 ? "Task changed concurrently. Reload it and retry." : "An unexpected error occurred.",
            Instance = context.Request.Path,
            Extensions = { ["traceId"] = context.TraceIdentifier }
        }, options: null, contentType: "application/problem+json", cancellationToken: ct);
        return true;
    }
}
