namespace HelpDesk.Application.Features.Auth;

/// <summary>
/// Token and user profile returned upon successful login.
/// </summary>
public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    UserProfileDto User);
