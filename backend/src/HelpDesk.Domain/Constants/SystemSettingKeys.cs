namespace HelpDesk.Domain.Constants;

/// <summary>
/// Well-known configuration keys stored in the SystemSettings table.
/// </summary>
public static class SystemSettingKeys
{
    public const string DefaultSupportCapacity = "DefaultSupportCapacity";
    public const string AutoAssignmentEnabled = "AutoAssignmentEnabled";
    public const string MaxAttachmentSizeBytes = "MaxAttachmentSizeBytes";
    public const string AllowedAttachmentExtensions = "AllowedAttachmentExtensions";
    public const string TicketNumberPrefix = "TicketNumberPrefix";
}
