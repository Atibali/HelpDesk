using HelpDesk.Domain.Entities;
using HelpDesk.Infrastructure.Security;

namespace HelpDesk.UnitTests.Security;

public sealed class PasswordHasherServiceTests
{
    private readonly PasswordHasherService _sut = new();

    [Fact]
    public void HashAndVerifyPassword_WithMatchingPassword_ReturnsTrue()
    {
        var user = new User { Email = "employee1@helpdesk.local" };
        var hash = _sut.HashPassword(user, "Password123!");

        Assert.False(string.IsNullOrWhiteSpace(hash));
        Assert.NotEqual("Password123!", hash);
        Assert.True(_sut.VerifyPassword(user, hash, "Password123!"));
    }

    [Fact]
    public void VerifyPassword_WithWrongPassword_ReturnsFalse()
    {
        var user = new User { Email = "employee1@helpdesk.local" };
        var hash = _sut.HashPassword(user, "Password123!");

        Assert.False(_sut.VerifyPassword(user, hash, "WrongPass123!"));
    }
}
