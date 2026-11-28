namespace HelpDesk.Application.Features.System;

/// <summary>
/// Health and environment status payload returned by the system status endpoint.
/// </summary>
public sealed record SystemHealthResponse(
    string Service,
    string Status,
    string Environment,
    string DatabaseStatus,
    int SchemaTableCount,
    DateTime TimestampUtc);
