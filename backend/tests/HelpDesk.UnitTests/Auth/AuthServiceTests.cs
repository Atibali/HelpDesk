using HelpDesk.Application.Common.Options;
using HelpDesk.Application.Features.Auth;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using HelpDesk.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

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
        var jwt = new JwtTokenService(Options.Create(new JwtOptions
        {
            Issuer = "HelpDesk.Api",
            Audience = "HelpDesk.Client",
            SecretKey = "UNIT_TEST_JWT_SECRET_KEY_MINIMUM_32_CHARS",
            AccessTokenExpirationMinutes = 60
        }));

        return new AuthService(db, hasher, jwt);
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
    public async Task LoginAsync_WithValidCredentials_ReturnsTokenAndUpdatesLastLogin()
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
        Assert.False(string.IsNullOrWhiteSpace(result.Data.AccessToken));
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
}
