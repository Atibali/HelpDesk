namespace HelpDesk.Application.Features.Auth;

/// <summary>
/// Represents the outcome of an authentication operation without throwing control-flow exceptions.
/// </summary>
public sealed record AuthResult<T>(bool Succeeded, string Message, T? Data = default)
{
    public static AuthResult<T> Success(T data, string message) => new(true, message, data);
    public static AuthResult<T> Failure(string message) => new(false, message);
}
