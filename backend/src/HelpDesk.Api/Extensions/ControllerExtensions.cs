using System.Security.Claims;
using HelpDesk.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Api.Extensions;

public static class ControllerExtensions
{
    public static CurrentUserContext GetCurrentUser(this ControllerBase controller)
    {
        var userIdRaw = controller.User.FindFirstValue(ClaimTypes.NameIdentifier);
        _ = int.TryParse(userIdRaw, out var userId);

        var role = controller.User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        var deptRaw = controller.User.FindFirstValue("department_id");
        int? departmentId = int.TryParse(deptRaw, out var parsedDept) ? parsedDept : null;

        return new CurrentUserContext(userId, role, departmentId);
    }

    public static IActionResult ToActionResult<T>(this ControllerBase controller, ServiceResult<T> result, int successStatusCode = StatusCodes.Status200OK)
    {
        if (result.Succeeded)
        {
            return controller.StatusCode(successStatusCode, new ApiResponse<T>(true, result.Message, result.Data));
        }

        var errorPayload = new ApiResponse<object>(false, result.Message);

        return result.ErrorType switch
        {
            ServiceErrorType.NotFound => controller.NotFound(errorPayload),
            ServiceErrorType.Conflict => controller.Conflict(errorPayload),
            ServiceErrorType.Forbidden => controller.StatusCode(StatusCodes.Status403Forbidden, errorPayload),
            _ => controller.BadRequest(errorPayload)
        };
    }
}
