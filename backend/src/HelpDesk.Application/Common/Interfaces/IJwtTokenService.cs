using HelpDesk.Domain.Entities;

namespace HelpDesk.Application.Common.Interfaces;

/// <summary>
/// Generates signed JWT access tokens for authenticated users.
/// </summary>
public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user);
}
