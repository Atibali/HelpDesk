using System.Security.Claims;
using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    /// <summary>
    /// Authenticates a user by email and password and issues a JWT bearer token.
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
        var result = await authService.LoginAsync(request, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return Unauthorized(new ApiResponse<object>(false, result.Message));
        }

        return Ok(new ApiResponse<LoginResponse>(true, result.Message, result.Data));
    }

    /// <summary>
    /// Returns the currently authenticated user's profile from the JWT bearer token.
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
            return Unauthorized(new ApiResponse<object>(false, "Invalid authentication token."));
        }

        var result = await authService.GetCurrentUserAsync(userId, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return Unauthorized(new ApiResponse<object>(false, result.Message));
        }

        return Ok(new ApiResponse<UserProfileDto>(true, result.Message, result.Data));
    }

    /// <summary>
    /// Acknowledges user logout for stateless JWT sessions.
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public IActionResult Logout()
    {
        return Ok(new ApiResponse<object>(true, "Logged out successfully."));
    }
}
