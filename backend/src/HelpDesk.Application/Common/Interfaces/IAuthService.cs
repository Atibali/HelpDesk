using HelpDesk.Application.Features.Auth;

namespace HelpDesk.Application.Common.Interfaces;

/// <summary>
/// Handles authentication operations including login verification and current user lookup.
/// </summary>
public interface IAuthService
{
    Task<AuthResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<UserProfileDto>> GetCurrentUserAsync(int userId, CancellationToken cancellationToken = default);
    Task<AuthResult<object?>> ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken cancellationToken = default);
}
