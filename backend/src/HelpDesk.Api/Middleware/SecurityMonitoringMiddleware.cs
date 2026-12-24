using System.Security.Claims;
using HelpDesk.Application.Common.Interfaces;

namespace HelpDesk.Api.Middleware;

/// <summary>
/// Observes authentication/authorization failures (401/403) and records structured security events.
/// </summary>
public sealed class SecurityMonitoringMiddleware(
    RequestDelegate next,
    ISecurityMonitor securityMonitor)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        var path = context.Request.Path.Value ?? "/";
        if (!path.StartsWith("/api", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var statusCode = context.Response.StatusCode;
        if (statusCode != StatusCodes.Status401Unauthorized && statusCode != StatusCodes.Status403Forbidden)
        {
            return;
        }

        // Login 401s are already recorded with richer context by AuthController,
        // and GET /api/auth/me 401s are normal anonymous session-bootstrap probes on app load.
        if (statusCode == StatusCodes.Status401Unauthorized &&
            (path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase) ||
             (HttpMethods.IsGet(context.Request.Method) && path.Equals("/api/auth/me", StringComparison.OrdinalIgnoreCase))))
        {
            return;
        }

        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? userId = int.TryParse(userIdClaim, out var parsedId) ? parsedId : null;
        var userEmail = context.User.FindFirstValue(ClaimTypes.Email);

        if (statusCode == StatusCodes.Status401Unauthorized)
        {
            securityMonitor.RecordEvent(
                eventType: "UnauthorizedAccess",
                severity: "Warning",
                clientIp: clientIp,
                userId: userId,
                userEmail: userEmail,
                path: path,
                detail: $"Unauthenticated request to {context.Request.Method} {path} was rejected (401).");
        }
        else
        {
            securityMonitor.RecordEvent(
                eventType: "ForbiddenAccess",
                severity: "Warning",
                clientIp: clientIp,
                userId: userId,
                userEmail: userEmail,
                path: path,
                detail: $"Authenticated user attempted unauthorized action {context.Request.Method} {path} (403).");
        }
    }
}
