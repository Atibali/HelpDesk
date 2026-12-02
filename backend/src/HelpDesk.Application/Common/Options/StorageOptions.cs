namespace HelpDesk.Application.Common.Options;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string AttachmentsRootPath { get; set; } = "Storage/Attachments";
    public int MaxFilesPerTicket { get; set; } = 5;
}
