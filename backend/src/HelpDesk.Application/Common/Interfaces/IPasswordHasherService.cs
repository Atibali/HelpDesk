using HelpDesk.Domain.Entities;

namespace HelpDesk.Application.Common.Interfaces;

/// <summary>
/// Provides secure password hashing and verification for user accounts.
/// </summary>
public interface IPasswordHasherService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string passwordHash, string providedPassword);
}
