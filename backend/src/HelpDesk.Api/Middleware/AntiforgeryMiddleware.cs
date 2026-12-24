using System.Security.Claims;
using HelpDesk.Application.Common.Interfaces;
using Microsoft.AspNetCore.Antiforgery;

namespace HelpDesk.Api.Middleware;

public sealed class AntiforgeryMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery, ISecurityMonitor securityMonitor)
    {
        if (HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method) || HttpMethods.IsPatch(context.Request.Method) || HttpMethods.IsDelete(context.Request.Method))
        {
            try { await antiforgery.ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException)
            {
                var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int? userId = int.TryParse(userIdClaim, out var parsedId) ? parsedId : null;
                securityMonitor.RecordEvent(
                    eventType: "CsrfValidationFailed",
                    severity: "Warning",
                    clientIp: clientIp,
                    userId: userId,
                    userEmail: context.User.FindFirstValue(ClaimTypes.Email),
                    path: context.Request.Path.Value,
                    detail: $"Missing or invalid CSRF token on {context.Request.Method} {context.Request.Path.Value}.");

                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { success = false, message = "A valid CSRF token is required." });
                return;
            }
        }
        await next(context);
    }
}
