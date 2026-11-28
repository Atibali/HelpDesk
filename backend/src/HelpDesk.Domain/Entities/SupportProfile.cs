using HelpDesk.Domain.Enums;

namespace HelpDesk.Domain.Entities;

/// <summary>
/// Availability, eligibility, and active-ticket capacity configuration for a Support Team member.
/// </summary>
public class SupportProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public bool IsAvailable { get; set; } = true;
    public bool IsEligibleForAutoAssign { get; set; } = true;
    public int MaxActiveTickets { get; set; } = 3;
    public TicketCategory? SpecialtyCategory { get; set; }
    public DateTime? LastAssignedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public User User { get; set; } = null!;
}
