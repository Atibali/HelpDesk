using System.ComponentModel.DataAnnotations;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Tickets;

public sealed record TicketAvailableActionsDto(
    bool CanUpdateDetails,
    bool CanStartWork,
    bool CanResolve,
    bool CanReopen,
    bool CanClose,
    bool CanComment,
    bool CanPostInternalNote,
    bool CanReview = false);

public sealed class UpdateTicketRequest
{
    [Required]
    [StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(4000, MinimumLength = 10)]
    public string Description { get; set; } = string.Empty;

    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; }
}

public sealed class ChangeTicketStatusRequest
{
    public TicketStatus TargetStatus { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }
}

public sealed class ResolveTicketRequest
{
    [Required(ErrorMessage = "Resolution notes are required.")]
    [StringLength(2000, MinimumLength = 5)]
    public string ResolutionNotes { get; set; } = string.Empty;
}

public sealed class ReopenTicketRequest
{
    [Required(ErrorMessage = "A reason is required to reopen a ticket.")]
    [StringLength(1000, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;
}

public sealed class CloseTicketRequest
{
    [StringLength(1000)]
    public string? Remarks { get; set; }
}

public sealed class AddCommentRequest
{
    [Required(ErrorMessage = "Comment text is required.")]
    [StringLength(2000, MinimumLength = 2)]
    public string CommentText { get; set; } = string.Empty;

    public bool IsInternalNote { get; set; }
}

public sealed class ReviewTicketRequest
{
    public ReviewStatus Decision { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    public bool CloseTicket { get; set; }
}
