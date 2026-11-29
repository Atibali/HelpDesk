using System.ComponentModel.DataAnnotations;

namespace HelpDesk.Application.Features.Auth;

/// <summary>
/// Credentials payload submitted to the login endpoint.
/// </summary>
public sealed class LoginRequest
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "A valid email address is required.")]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    [MaxLength(128)]
    public string Password { get; set; } = string.Empty;
}
