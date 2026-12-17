using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using HelpDesk.Application.Common.Options;
using HelpDesk.Domain.Entities;
using HelpDesk.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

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

    private static TokenValidationParameters CreateProgramValidationParameters(
        string secret = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_32_CHARACTERS_LONG",
        string issuer = "HelpDesk.Api",
        string audience = "HelpDesk.Client") => new()
    {
        ValidateIssuer = true,
        ValidIssuer = issuer,
        ValidateAudience = true,
        ValidAudience = audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        RoleClaimType = ClaimTypes.Role,
        NameClaimType = ClaimTypes.NameIdentifier
    };

    [Fact]
    public void ValidateToken_ValidIssuedToken_Succeeds()
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "HelpDesk.Api",
            Audience = "HelpDesk.Client",
            SecretKey = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_32_CHARACTERS_LONG",
            AccessTokenExpirationMinutes = 15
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

        var (token, _) = sut.GenerateAccessToken(user);
        var handler = new JwtSecurityTokenHandler();

        var principal = handler.ValidateToken(token, CreateProgramValidationParameters(), out var validated);

        Assert.NotNull(validated);
        Assert.Equal("42", principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("Employee", principal.FindFirstValue(ClaimTypes.Role));
    }

    [Fact]
    public void ValidateToken_ExpiredTokenBeyondClockSkew_IsRejected()
    {
        const string secret = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_32_CHARACTERS_LONG";
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var now = DateTime.UtcNow;

        var expiredToken = new JwtSecurityToken(
            issuer: "HelpDesk.Api",
            audience: "HelpDesk.Client",
            claims: [new Claim(ClaimTypes.NameIdentifier, "42"), new Claim(ClaimTypes.Role, "Admin")],
            notBefore: now.AddMinutes(-10),
            expires: now.AddSeconds(-45), // Past 30s ClockSkew configured in Program.cs
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        var raw = new JwtSecurityTokenHandler().WriteToken(expiredToken);
        var handler = new JwtSecurityTokenHandler();

        Assert.Throws<SecurityTokenExpiredException>(() =>
            handler.ValidateToken(raw, CreateProgramValidationParameters(secret), out _));
    }

    [Fact]
    public void ValidateToken_TamperedPayloadOrSignatureOrAlgNone_IsRejected()
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "HelpDesk.Api",
            Audience = "HelpDesk.Client",
            SecretKey = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_32_CHARACTERS_LONG",
            AccessTokenExpirationMinutes = 15
        });

        var sut = new JwtTokenService(options);
        var user = new User
        {
            Id = 42,
            EmployeeCode = "EMP-0042",
            FullName = "Jamie Employee",
            Email = "employee1@helpdesk.local",
            Role = new Role { Id = 1, Name = "Employee" }
        };

        var (token, _) = sut.GenerateAccessToken(user);
        var parts = token.Split('.');
        var handler = new JwtSecurityTokenHandler();
        var validationParams = CreateProgramValidationParameters();

        // 1. Tamper payload (escalate role Employee -> Admin while keeping original signature)
        var payloadJson = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1]));
        var tamperedPayloadJson = payloadJson.Replace("\"Employee\"", "\"Admin\"", StringComparison.Ordinal);
        var tamperedPayloadToken = $"{parts[0]}.{Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes(tamperedPayloadJson))}.{parts[2]}";
        Assert.ThrowsAny<SecurityTokenException>(() =>
            handler.ValidateToken(tamperedPayloadToken, validationParams, out _));

        // 2. Tamper signature
        var sigChars = parts[2].ToCharArray();
        sigChars[0] = sigChars[0] == 'A' ? 'B' : 'A';
        var tamperedSigToken = $"{parts[0]}.{parts[1]}.{new string(sigChars)}";
        Assert.ThrowsAny<SecurityTokenException>(() =>
            handler.ValidateToken(tamperedSigToken, validationParams, out _));

        // 3. Unsigned alg=none token
        var noneHeader = Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes("{\"alg\":\"none\",\"typ\":\"JWT\"}"));
        var algNoneToken = $"{noneHeader}.{parts[1]}.";
        Assert.ThrowsAny<SecurityTokenException>(() =>
            handler.ValidateToken(algNoneToken, validationParams, out _));
    }

    [Fact]
    public void ValidateToken_WrongKeyWrongIssuerWrongAudienceAndMalformed_AreRejected()
    {
        var handler = new JwtSecurityTokenHandler();
        var validationParams = CreateProgramValidationParameters();

        var wrongKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("DIFFERENT_SECRET_KEY_THAT_IS_32_PLUS_CHARS_LONG"));
        var wrongKeyToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "HelpDesk.Api",
            audience: "HelpDesk.Client",
            claims: [new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Role, "Admin")],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(wrongKey, SecurityAlgorithms.HmacSha256)));

        Assert.ThrowsAny<SecurityTokenException>(() =>
            handler.ValidateToken(wrongKeyToken, validationParams, out _));

        var validKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("TEST_SECRET_KEY_THAT_IS_AT_LEAST_32_CHARACTERS_LONG"));
        var wrongIssuerToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "Evil.Issuer",
            audience: "HelpDesk.Client",
            claims: [new Claim(ClaimTypes.NameIdentifier, "1")],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(validKey, SecurityAlgorithms.HmacSha256)));

        Assert.Throws<SecurityTokenInvalidIssuerException>(() =>
            handler.ValidateToken(wrongIssuerToken, validationParams, out _));

        var wrongAudienceToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "HelpDesk.Api",
            audience: "Wrong.Audience",
            claims: [new Claim(ClaimTypes.NameIdentifier, "1")],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(validKey, SecurityAlgorithms.HmacSha256)));

        Assert.Throws<SecurityTokenInvalidAudienceException>(() =>
            handler.ValidateToken(wrongAudienceToken, validationParams, out _));

        Assert.ThrowsAny<Exception>(() =>
            handler.ValidateToken("not.a.valid-jwt", validationParams, out _));
    }
}
