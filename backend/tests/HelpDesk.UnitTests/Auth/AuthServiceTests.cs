using HelpDesk.Application.Features.Auth;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using HelpDesk.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Auth;

public sealed class AuthServiceTests
{
    private static HelpDeskDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"HelpDeskAuthTest_{Guid.NewGuid()}")
            .Options;

        return new HelpDeskDbContext(options);
    }

    private static AuthService CreateAuthService(HelpDeskDbContext db)
    {
        var hasher = new PasswordHasherService();
        return new AuthService(db, hasher);
    }

    private static async Task<User> SeedUserAsync(HelpDeskDbContext db, bool isActive = true)
    {
        var role = new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" };
        var dept = new Department { Id = 1, Code = "ENG", Name = "Engineering", IsActive = true };
        db.Roles.Add(role);
        db.Departments.Add(dept);

        var hasher = new PasswordHasherService();
        var user = new User
        {
            Id = 10,
            EmployeeCode = "EMP-0010",
            FullName = "Test User",
            Email = "test.user@helpdesk.local",
            RoleId = role.Id,
            DepartmentId = dept.Id,
            IsActive = isActive
        };
        user.PasswordHash = hasher.HashPassword(user, "Password123!");

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task LoginAsync_WithValidCredentials_ReturnsProfileAndUpdatesLastLogin()
    {
        await using var db = CreateContext();
        var user = await SeedUserAsync(db);
        var sut = CreateAuthService(db);

        var result = await sut.LoginAsync(new LoginRequest
        {
            Email = "  TEST.USER@helpdesk.local ",
            Password = "Password123!"
        });

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal("Employee", result.Data.User.Role);
        Assert.Equal("Engineering", result.Data.User.DepartmentName);
        Assert.NotNull(user.LastLoginAtUtc);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_Fails()
    {
        await using var db = CreateContext();
        await SeedUserAsync(db);
        var sut = CreateAuthService(db);

        var result = await sut.LoginAsync(new LoginRequest
        {
            Email = "test.user@helpdesk.local",
            Password = "WrongPassword!"
        });

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task LoginAsync_WithInactiveUser_Fails()
    {
        await using var db = CreateContext();
        await SeedUserAsync(db, isActive: false);
        var sut = CreateAuthService(db);

        var result = await sut.LoginAsync(new LoginRequest
        {
            Email = "test.user@helpdesk.local",
            Password = "Password123!"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("inactive", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetCurrentUserAsync_WithActiveUser_ReturnsProfile()
    {
        await using var db = CreateContext();
        var user = await SeedUserAsync(db);
        var sut = CreateAuthService(db);

        var result = await sut.GetCurrentUserAsync(user.Id);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal(user.Email, result.Data.Email);
    }

    [Fact]
    public async Task ChangePasswordAsync_WithValidRequest_UpdatesPasswordHash()
    {
        await using var db = CreateContext();
        var user = await SeedUserAsync(db);
        var sut = CreateAuthService(db);

        var changeResult = await sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = "Password123!",
            NewPassword = "NewStrong!Password9",
            ConfirmNewPassword = "NewStrong!Password9"
        });

        Assert.True(changeResult.Succeeded);

        var oldLogin = await sut.LoginAsync(new LoginRequest
        {
            Email = user.Email,
            Password = "Password123!"
        });
        Assert.False(oldLogin.Succeeded);

        var newLogin = await sut.LoginAsync(new LoginRequest
        {
            Email = user.Email,
            Password = "NewStrong!Password9"
        });
        Assert.True(newLogin.Succeeded);
    }

    [Fact]
    public async Task ChangePasswordAsync_WithIncorrectCurrentPassword_Fails()
    {
        await using var db = CreateContext();
        var user = await SeedUserAsync(db);
        var sut = CreateAuthService(db);

        var result = await sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = "WrongPassword!",
            NewPassword = "NewStrong!Password9",
            ConfirmNewPassword = "NewStrong!Password9"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("incorrect", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ChangePasswordAsync_WithWeakPassword_Fails()
    {
        await using var db = CreateContext();
        var user = await SeedUserAsync(db);
        var sut = CreateAuthService(db);

        var result = await sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = "Password123!",
            NewPassword = "weak",
            ConfirmNewPassword = "weak"
        });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenNewPasswordMatchesCurrent_Fails()
    {
        await using var db = CreateContext();
        var user = await SeedUserAsync(db);
        var sut = CreateAuthService(db);

        var result = await sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest
        {
            CurrentPassword = "Password123!",
            NewPassword = "Password123!",
            ConfirmNewPassword = "Password123!"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("different", result.Message, StringComparison.OrdinalIgnoreCase);
    }
}
