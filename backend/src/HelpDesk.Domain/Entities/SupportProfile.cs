using HelpDesk.Domain.Enums;

namespace HelpDesk.Domain.Entities;

/// <summary>
/// Availability, eligibility, technical skills, cross-department permission, and active-ticket capacity configuration for a Support Team member.
/// </summary>
public class SupportProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public bool IsAvailable { get; set; } = true;
    public bool IsEligibleForAutoAssign { get; set; } = true;
    public bool CanHandleCrossDepartment { get; set; } = true;
    public int MaxActiveTickets { get; set; } = 3;
    public TicketCategory? SpecialtyCategory { get; set; }
    public DateTime? LastAssignedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public User User { get; set; } = null!;
    public ICollection<SupportMemberSkill> Skills { get; set; } = new List<SupportMemberSkill>();

    /// <summary>
    /// Checks whether the support member has the technical skill required for the given ticket category.
    /// </summary>
    public bool HasSkill(TicketCategory category)
    {
        if (Skills.Count > 0)
        {
            return Skills.Any(s => s.Category == category);
        }

        return SpecialtyCategory == category;
    }

    /// <summary>
    /// Returns the distinct, consistently ordered list of technical category skills configured on this profile.
    /// </summary>
    public IReadOnlyList<TicketCategory> GetEffectiveSkills()
    {
        if (Skills.Count > 0)
        {
            return Skills
                .Select(s => s.Category)
                .Distinct()
                .OrderBy(c => (int)c)
                .ToList();
        }

        return SpecialtyCategory.HasValue ? [SpecialtyCategory.Value] : [];
    }
}
