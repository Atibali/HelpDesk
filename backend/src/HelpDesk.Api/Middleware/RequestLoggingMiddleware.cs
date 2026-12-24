using System.Diagnostics;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace HelpDesk.Api.Middleware;

/// <summary>
/// Propagates or assigns a sanitized correlation ID, establishes a structured logging scope,
/// and logs HTTP request completion with status code, user context, and latency.
/// </summary>
public sealed partial class RequestLoggingMiddleware(
    RequestDelegate next,
    ILogger<RequestLoggingMiddleware> logger)
{
    public const string CorrelationIdHeader = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context.Request.Headers[CorrelationIdHeader].FirstOrDefault());
        context.TraceIdentifier = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationIdHeader] = correlationId;
            return Task.CompletedTask;
        });

        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "/";

        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = correlationId,
            ["RequestMethod"] = method,
            ["RequestPath"] = path,
            ["ClientIp"] = clientIp
        });

        var startTimestamp = Stopwatch.GetTimestamp();
        await next(context);
        var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

        var statusCode = context.Response.StatusCode;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
        var userRole = context.User.FindFirstValue(ClaimTypes.Role) ?? "none";

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0}ms (UserId={UserId}, Role={UserRole}, ClientIp={ClientIp})",
                method, path, statusCode, elapsedMs, userId, userRole, clientIp);
        }
        else if (statusCode == StatusCodes.Status401Unauthorized &&
                 HttpMethods.IsGet(method) &&
                 path.Equals("/api/auth/me", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogDebug(
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0}ms (anonymous session check)",
                method, path, statusCode, elapsedMs);
        }
        else if (statusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden or StatusCodes.Status429TooManyRequests)
        {
            logger.LogWarning(
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0}ms (UserId={UserId}, Role={UserRole}, ClientIp={ClientIp})",
                method, path, statusCode, elapsedMs, userId, userRole, clientIp);
        }
        else if (path.Equals("/api/health/live", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogDebug(
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0}ms",
                method, path, statusCode, elapsedMs);
        }
        else
        {
            logger.LogInformation(
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0}ms (UserId={UserId}, Role={UserRole})",
                method, path, statusCode, elapsedMs, userId, userRole);
        }
    }

    private static string ResolveCorrelationId(string? incoming)
    {
        if (!string.IsNullOrWhiteSpace(incoming))
        {
            var trimmed = incoming.Trim();
            if (trimmed.Length <= 64 && SafeCorrelationIdRegex().IsMatch(trimmed))
            {
                return trimmed;
            }
        }

        return Guid.NewGuid().ToString("N");
    }

    [GeneratedRegex("^[A-Za-z0-9\\-_]+$")]
    private static partial Regex SafeCorrelationIdRegex();
}
