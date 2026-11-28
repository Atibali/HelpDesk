using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.System;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController(
    HelpDeskDbContext dbContext,
    IHostEnvironment environment) : ControllerBase
{
    /// <summary>
    /// Verifies API availability, database connectivity, and schema readiness.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<SystemHealthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<SystemHealthResponse>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        var tableCount = 0;

        if (canConnect)
        {
            tableCount = await dbContext.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_NAME <> '__EFMigrationsHistory'")
                .SingleAsync(cancellationToken);
        }

        var status = canConnect ? "Healthy" : "Degraded";
        var dbStatus = canConnect ? "Connected" : "Disconnected";

        var payload = new SystemHealthResponse(
            Service: "HelpDesk.Api",
            Status: status,
            Environment: environment.EnvironmentName,
            DatabaseStatus: dbStatus,
            SchemaTableCount: tableCount,
            TimestampUtc: DateTime.UtcNow);

        if (!canConnect)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiResponse<SystemHealthResponse>(false, "Database connection failed.", payload));
        }

        return Ok(new ApiResponse<SystemHealthResponse>(true, "API and database are healthy.", payload));
    }
}
