namespace HelpDesk.Application.Common.Models;

/// <summary>
/// Standard response envelope for API endpoints.
/// </summary>
public sealed record ApiResponse<T>(bool Success, string Message, T? Data = default);
