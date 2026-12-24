using System.Diagnostics;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Common.Options;
using HelpDesk.Application.Features.System;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[DisableRateLimiting]
public sealed class HealthController(
    HelpDeskDbContext dbContext,
    IHostEnvironment environment,
    IOptions<StorageOptions> storageOptions,
    IConfiguration configuration,
    ILogger<HealthController> logger) : ControllerBase
{
    private static readonly DateTime ProcessStartedAtUtc = Process.GetCurrentProcess().StartTime.ToUniversalTime();

    /// <summary>
    /// Verifies API availability, database connectivity, storage readiness, and process telemetry.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<SystemHealthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<SystemHealthResponse>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var (payload, isHealthy) = await EvaluateHealthAsync(cancellationToken);

        if (!isHealthy)
        {
            logger.LogWarning(
                "Health check reported {Status} (DatabaseStatus={DatabaseStatus}, LatencyMs={DatabaseLatencyMs:0.0})",
                payload.Status,
                payload.DatabaseStatus,
                payload.DatabaseLatencyMs);

            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiResponse<SystemHealthResponse>(false, "One or more critical health checks failed.", payload));
        }

        return Ok(new ApiResponse<SystemHealthResponse>(true, "API and database are healthy.", payload));
    }

    /// <summary>
    /// Lightweight liveness probe confirming the API process is responsive.
    /// </summary>
    [HttpGet("live")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public IActionResult Live()
    {
        var uptimeSeconds = Math.Round((DateTime.UtcNow - ProcessStartedAtUtc).TotalSeconds, 1);
        return Ok(new ApiResponse<object>(true, "Service is alive.", new
        {
            service = "HelpDesk.Api",
            status = "Alive",
            environment = environment.EnvironmentName,
            uptimeSeconds,
            timestampUtc = DateTime.UtcNow
        }));
    }

    /// <summary>
    /// Readiness probe verifying database and storage dependencies can serve traffic.
    /// </summary>
    [HttpGet("ready")]
    [ProducesResponseType(typeof(ApiResponse<SystemHealthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<SystemHealthResponse>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Ready(CancellationToken cancellationToken)
    {
        var (payload, isHealthy) = await EvaluateHealthAsync(cancellationToken);
        if (!isHealthy)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiResponse<SystemHealthResponse>(false, "Service is not ready.", payload));
        }

        return Ok(new ApiResponse<SystemHealthResponse>(true, "Service is ready.", payload));
    }

    private async Task<(SystemHealthResponse Payload, bool IsHealthy)> EvaluateHealthAsync(CancellationToken cancellationToken)
    {
        var checks = new List<HealthCheckComponentDto>();

        var dbStopwatch = Stopwatch.StartNew();
        var canConnect = false;
        var tableCount = 0;
        string? dbError = null;

        try
        {
            canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
            if (canConnect && dbContext.Database.IsRelational())
            {
                tableCount = await dbContext.Database
                    .SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_NAME <> '__EFMigrationsHistory'")
                    .SingleAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            canConnect = false;
            dbError = ex.Message;
            logger.LogError(ex, "Database health check failed.");
        }
        finally
        {
            dbStopwatch.Stop();
        }

        var dbLatencyMs = Math.Round(dbStopwatch.Elapsed.TotalMilliseconds, 2);
        checks.Add(new HealthCheckComponentDto(
            Name: "database",
            Status: canConnect ? "Healthy" : "Unhealthy",
            DurationMs: dbLatencyMs,
            Description: canConnect
                ? (dbContext.Database.IsRelational() ? $"Connected ({tableCount} tables)" : "Connected (InMemory)")
                : (dbError ?? "Database connection failed.")));

        var storageCheck = CheckDirectory("attachment_storage", ResolveStoragePath(), createIfMissing: true);
        checks.Add(storageCheck);

        var keyRingPath = configuration["DataProtection:KeyRingPath"];
        if (!string.IsNullOrWhiteSpace(keyRingPath))
        {
            checks.Add(CheckDirectory("data_protection_keys", keyRingPath, createIfMissing: false));
        }

        var memoryMb = Math.Round(GC.GetTotalMemory(forceFullCollection: false) / (1024.0 * 1024.0), 2);
        checks.Add(new HealthCheckComponentDto(
            Name: "memory",
            Status: "Healthy",
            DurationMs: 0,
            Description: $"Managed heap {memoryMb:0.##} MB"));

        var allHealthy = canConnect && checks.All(c => c.Status != "Unhealthy");
        var status = !canConnect
            ? "Unhealthy"
            : checks.Any(c => c.Status != "Healthy")
                ? "Degraded"
                : "Healthy";

        var uptimeSeconds = Math.Round((DateTime.UtcNow - ProcessStartedAtUtc).TotalSeconds, 1);

        var payload = new SystemHealthResponse(
            Service: "HelpDesk.Api",
            Status: status,
            Environment: environment.EnvironmentName,
            DatabaseStatus: canConnect ? "Connected" : "Disconnected",
            SchemaTableCount: tableCount,
            TimestampUtc: DateTime.UtcNow,
            UptimeSeconds: uptimeSeconds,
            DatabaseLatencyMs: dbLatencyMs,
            MemoryAllocatedMb: memoryMb,
            Checks: checks);

        return (payload, allHealthy);
    }

    private string ResolveStoragePath()
    {
        var configured = storageOptions.Value.AttachmentsRootPath;
        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(environment.ContentRootPath, configured);
    }

    private static HealthCheckComponentDto CheckDirectory(string name, string path, bool createIfMissing)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            if (createIfMissing && !Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }

            var exists = Directory.Exists(path);
            sw.Stop();
            return new HealthCheckComponentDto(
                Name: name,
                Status: exists ? "Healthy" : "Degraded",
                DurationMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                Description: exists ? "Directory accessible" : "Directory not found");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new HealthCheckComponentDto(
                Name: name,
                Status: "Unhealthy",
                DurationMs: Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                Description: ex.Message);
        }
    }
}
