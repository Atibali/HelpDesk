using System.Net;
using System.Text.Json;
using HelpDesk.Application.Common.Models;

namespace HelpDesk.Api.Middleware;

/// <summary>
/// Catches unhandled exceptions and returns a consistent JSON error payload.
/// </summary>
public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger,
    IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);

            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            context.Response.ContentType = "application/json";

            var message = environment.IsDevelopment()
                ? ex.Message
                : "An unexpected server error occurred.";

            var payload = new ApiResponse<object>(false, message);
            await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
        }
    }
}
