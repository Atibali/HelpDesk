namespace HelpDesk.Application.Features.Tickets;

public sealed record CreateTicketResponse(
    int Id,
    string TicketNumber,
    string Title,
    string Category,
    string Priority,
    string Status,
    DateTime CreatedAtUtc,
    string AssignmentState = "Unassigned",
    string? AssignedToName = null,
    string ReviewStatus = "Pending",
    bool RequiresReportingHeadResolution = false);
