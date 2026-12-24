namespace HelpDesk.Application.Features.System;

/// <summary>
/// Individual dependency or subsystem health check result.
/// </summary>
public sealed record HealthCheckComponentDto(
    string Name,
    string Status,
    double DurationMs,
    string? Description = null);

/// <summary>
/// Health and environment status payload returned by the system status endpoint.
/// </summary>
public sealed record SystemHealthResponse(
    string Service,
    string Status,
    string Environment,
    string DatabaseStatus,
    int SchemaTableCount,
    DateTime TimestampUtc,
    double UptimeSeconds = 0,
    double DatabaseLatencyMs = 0,
    double MemoryAllocatedMb = 0,
    IReadOnlyList<HealthCheckComponentDto>? Checks = null);
