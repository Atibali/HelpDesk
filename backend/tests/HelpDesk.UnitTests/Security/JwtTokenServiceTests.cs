using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HelpDesk.Application.Common.Options;
using HelpDesk.Domain.Entities;
using HelpDesk.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace HelpDesk.UnitTests.Security;

public sealed class JwtTokenServiceTests
{
    [Fact]
    public void GenerateAccessToken_ContainsExpectedIdentityAndRoleClaims()
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "HelpDesk.Api",
            Audience = "HelpDesk.Client",
            SecretKey = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_32_CHARACTERS_LONG",
            AccessTokenExpirationMinutes = 45
        });

        var sut = new JwtTokenService(options);
        var user = new User
        {
            Id = 42,
            EmployeeCode = "EMP-0042",
            FullName = "Jamie Employee",
            Email = "employee1@helpdesk.local",
            DepartmentId = 2,
            Role = new Role { Id = 1, Name = "Employee" }
        };

        var (token, expiresAtUtc) = sut.GenerateAccessToken(user);
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal("HelpDesk.Api", parsed.Issuer);
        Assert.Contains("HelpDesk.Client", parsed.Audiences);
        Assert.Equal("42", parsed.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("Employee", parsed.Claims.First(c => c.Type == ClaimTypes.Role).Value);
        Assert.Equal("2", parsed.Claims.First(c => c.Type == "department_id").Value);
        Assert.True(expiresAtUtc > DateTime.UtcNow.AddMinutes(40));
    }

    [Fact]
    public void GenerateAccessToken_ThrowsWhenSecretKeyIsTooShort()
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "HelpDesk.Api",
            Audience = "HelpDesk.Client",
            SecretKey = "short"
        });

        var sut = new JwtTokenService(options);
        var user = new User { Id = 1, Email = "a@b.com", Role = new Role { Id = 1, Name = "Employee" } };

        Assert.Throws<InvalidOperationException>(() => sut.GenerateAccessToken(user));
    }
}
