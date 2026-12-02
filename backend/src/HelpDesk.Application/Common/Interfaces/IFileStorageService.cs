namespace HelpDesk.Application.Common.Interfaces;

public interface IFileStorageService
{
    Task<string> SaveAsync(
        string folderName,
        string storedFileName,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(
        string relativePath,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string relativePath,
        CancellationToken cancellationToken = default);
}
