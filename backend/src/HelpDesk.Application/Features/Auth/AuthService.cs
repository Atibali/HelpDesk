using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Auth;

/// <summary>
/// Implements credential verification, JWT token issuance, and active user profile retrieval.
/// </summary>
public sealed class AuthService(
    IHelpDeskDbContext dbContext,
    IPasswordHasherService passwordHasher,
    IJwtTokenService jwtTokenService) : IAuthService
{
    public async Task<AuthResult<LoginResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await dbContext.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user is null)
        {
            return AuthResult<LoginResponse>.Failure("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            return AuthResult<LoginResponse>.Failure("Your account is inactive. Please contact an administrator.");
        }

        if (!passwordHasher.VerifyPassword(user, user.PasswordHash, request.Password))
        {
            return AuthResult<LoginResponse>.Failure("Invalid email or password.");
        }

        var nowUtc = DateTime.UtcNow;
        user.LastLoginAtUtc = nowUtc;
        user.UpdatedAtUtc = nowUtc;
        await dbContext.SaveChangesAsync(cancellationToken);

        var (token, expiresAtUtc) = jwtTokenService.GenerateAccessToken(user);
        var profile = MapToProfile(user);

        return AuthResult<LoginResponse>.Success(
            new LoginResponse(token, expiresAtUtc, profile),
            "Login successful.");
    }

    public async Task<AuthResult<UserProfileDto>> GetCurrentUserAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            return AuthResult<UserProfileDto>.Failure("Authenticated user account was not found or is inactive.");
        }

        return AuthResult<UserProfileDto>.Success(MapToProfile(user), "User profile retrieved.");
    }

    private static UserProfileDto MapToProfile(User user) => new(
        Id: user.Id,
        EmployeeCode: user.EmployeeCode,
        FullName: user.FullName,
        Email: user.Email,
        Role: user.Role.Name,
        DepartmentId: user.DepartmentId,
        DepartmentName: user.Department?.Name,
        LastLoginAtUtc: user.LastLoginAtUtc);
}
