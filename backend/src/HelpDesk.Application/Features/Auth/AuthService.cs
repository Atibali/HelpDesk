using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Auth;

/// <summary>
/// Implements credential verification and active user profile retrieval for cookie-backed sessions.
/// </summary>
public sealed class AuthService(
    IHelpDeskDbContext dbContext,
    IPasswordHasherService passwordHasher) : IAuthService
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

        var profile = MapToProfile(user);

        return AuthResult<LoginResponse>.Success(
            new LoginResponse(profile),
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

    public async Task<AuthResult<object?>> ChangePasswordAsync(
        int userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            return AuthResult<object?>.Failure("Authenticated user account was not found or is inactive.");
        }

        if (!passwordHasher.VerifyPassword(user, user.PasswordHash, request.CurrentPassword))
        {
            return AuthResult<object?>.Failure("Current password is incorrect.");
        }

        if (request.NewPassword != request.ConfirmNewPassword)
        {
            return AuthResult<object?>.Failure("New password and confirmation do not match.");
        }

        if (passwordHasher.VerifyPassword(user, user.PasswordHash, request.NewPassword))
        {
            return AuthResult<object?>.Failure("New password must be different from your current password.");
        }

        var complexityError = ValidatePasswordComplexity(request.NewPassword);
        if (complexityError is not null)
        {
            return AuthResult<object?>.Failure(complexityError);
        }

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return AuthResult<object?>.Success(null, "Password changed successfully.");
    }

    private static string? ValidatePasswordComplexity(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8)
        {
            return "New password must be at least 8 characters long.";
        }

        if (password.Length > 128)
        {
            return "New password cannot exceed 128 characters.";
        }

        if (!password.Any(char.IsUpper))
        {
            return "New password must contain at least one uppercase letter.";
        }

        if (!password.Any(char.IsLower))
        {
            return "New password must contain at least one lowercase letter.";
        }

        if (!password.Any(char.IsDigit))
        {
            return "New password must contain at least one number.";
        }

        if (!password.Any(c => !char.IsLetterOrDigit(c)))
        {
            return "New password must contain at least one special character.";
        }

        return null;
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
