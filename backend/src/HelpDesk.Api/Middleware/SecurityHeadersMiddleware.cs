namespace HelpDesk.Api.Middleware;

/// <summary>
/// Applies defensive HTTP security and cache-control headers to API responses.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string ApiContentSecurityPolicy =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    private const string SwaggerContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'";

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        headers["Content-Security-Policy"] = context.Request.Path.StartsWithSegments("/swagger")
            ? SwaggerContentSecurityPolicy
            : ApiContentSecurityPolicy;

        if (context.Request.Path.StartsWithSegments("/api"))
        {
            headers.TryAdd("Cache-Control", "no-store, no-cache, must-revalidate");
            headers.TryAdd("Pragma", "no-cache");
        }

        await next(context);
    }
}
