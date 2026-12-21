namespace HelpDesk.Application.Features.Auth;

/// <summary>
/// Non-sensitive user profile returned upon successful login.
/// </summary>
public sealed record LoginResponse(UserProfileDto User);
