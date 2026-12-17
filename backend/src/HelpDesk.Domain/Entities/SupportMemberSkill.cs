using HelpDesk.Domain.Enums;

namespace HelpDesk.Domain.Entities;

/// <summary>
/// Represents a ticket category technical skill assigned to a Support Team member.
/// </summary>
public class SupportMemberSkill
{
    public int Id { get; set; }
    public int SupportProfileId { get; set; }
    public TicketCategory Category { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public SupportProfile SupportProfile { get; set; } = null!;
}
