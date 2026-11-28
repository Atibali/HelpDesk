namespace HelpDesk.Domain.Entities;

/// <summary>
/// Configurable system-level setting managed by Administrators (e.g., default support capacity).
/// </summary>
public class SystemSetting
{
    public int Id { get; set; }
    public string SettingKey { get; set; } = string.Empty;
    public string SettingValue { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? UpdatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public User? UpdatedByUser { get; set; }
}
