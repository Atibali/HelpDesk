namespace HelpDesk.Application.Common.Models;

public enum ServiceErrorType
{
    None = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Forbidden = 4
}

public sealed record ServiceResult<T>(
    bool Succeeded,
    string Message,
    T? Data = default,
    ServiceErrorType ErrorType = ServiceErrorType.None)
{
    public static ServiceResult<T> Ok(T data, string message = "Operation completed successfully.")
        => new(true, message, data, ServiceErrorType.None);

    public static ServiceResult<T> Fail(string message, ServiceErrorType errorType = ServiceErrorType.Validation)
        => new(false, message, default, errorType);
}
