using System.Security.Claims;
using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController(
    IAuthService authService,
    IAntiforgery antiforgery,
    ISecurityMonitor securityMonitor) : ControllerBase
{
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult GetCsrfToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { token = tokens.RequestToken });
    }
    /// <summary>
    /// Authenticates credentials, creates a server-side session, and issues an HttpOnly session cookie.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [ProducesResponseType(typeof(ApiResponse<LoginResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var normalizedEmail = request.Email?.Trim().ToLowerInvariant();
        var result = await authService.LoginAsync(request, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            securityMonitor.RecordEvent(
                eventType: "AuthLoginFailed",
                severity: "Warning",
                clientIp: clientIp,
                userId: null,
                userEmail: normalizedEmail,
                path: HttpContext.Request.Path.Value,
                detail: result.Message);

            return Unauthorized(new ApiResponse<object>(false, result.Message));
        }

        var profile = result.Data.User;
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, profile.Id.ToString()),
            new Claim(ClaimTypes.Name, profile.FullName),
            new Claim(ClaimTypes.Email, profile.Email),
            new Claim(ClaimTypes.Role, profile.Role),
            new Claim("DepartmentId", profile.DepartmentId?.ToString() ?? string.Empty)
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = true });

        securityMonitor.RecordEvent(
            eventType: "AuthLoginSucceeded",
            severity: "Information",
            clientIp: clientIp,
            userId: profile.Id,
            userEmail: profile.Email,
            path: HttpContext.Request.Path.Value,
            detail: $"User signed in with role {profile.Role}.");

        return Ok(new ApiResponse<LoginResponse>(true, result.Message, result.Data));
    }

    /// <summary>
    /// Checks whether the caller has an active session without returning 401 when anonymous.
    /// </summary>
    [HttpGet("session")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<UserProfileDto?>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Session(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (User.Identity?.IsAuthenticated != true || !int.TryParse(userIdClaim, out var userId))
        {
            return Ok(new ApiResponse<UserProfileDto?>(true, "No active session.", null));
        }

        var result = await authService.GetCurrentUserAsync(userId, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return Ok(new ApiResponse<UserProfileDto?>(true, "No active session.", null));
        }

        return Ok(new ApiResponse<UserProfileDto?>(true, result.Message, result.Data));
    }

    /// <summary>
    /// Returns the profile associated with the current server-side session.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UserProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new ApiResponse<object>(false, "Invalid authentication session."));
        }

        var result = await authService.GetCurrentUserAsync(userId, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return Unauthorized(new ApiResponse<object>(false, result.Message));
        }

        return Ok(new ApiResponse<UserProfileDto>(true, result.Message, result.Data));
    }

    /// <summary>
    /// Changes the authenticated user's password after verifying their current password.
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object?>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new ApiResponse<object>(false, "Invalid authentication session."));
        }

        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var email = User.FindFirstValue(ClaimTypes.Email);
        var result = await authService.ChangePasswordAsync(userId, request, cancellationToken);

        if (!result.Succeeded)
        {
            securityMonitor.RecordEvent(
                eventType: "AuthPasswordChangeFailed",
                severity: "Warning",
                clientIp: clientIp,
                userId: userId,
                userEmail: email,
                path: HttpContext.Request.Path.Value,
                detail: result.Message);

            return BadRequest(new ApiResponse<object>(false, result.Message));
        }

        securityMonitor.RecordEvent(
            eventType: "AuthPasswordChanged",
            severity: "Information",
            clientIp: clientIp,
            userId: userId,
            userEmail: email,
            path: HttpContext.Request.Path.Value,
            detail: "User changed their password.");

        return Ok(new ApiResponse<object?>(true, result.Message, null));
    }

    /// <summary>
    /// Revokes the server-side session and expires the session cookie.
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? userId = int.TryParse(userIdClaim, out var parsedId) ? parsedId : null;
        var email = User.FindFirstValue(ClaimTypes.Email);
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        securityMonitor.RecordEvent(
            eventType: "AuthLogout",
            severity: "Information",
            clientIp: clientIp,
            userId: userId,
            userEmail: email,
            path: HttpContext.Request.Path.Value,
            detail: "User signed out and session revoked.");

        return Ok(new ApiResponse<object>(true, "Logged out successfully."));
    }
}
