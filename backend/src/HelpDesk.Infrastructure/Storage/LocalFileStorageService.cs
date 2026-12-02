using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Options;
using Microsoft.Extensions.Options;

namespace HelpDesk.Infrastructure.Storage;

/// <summary>
/// Stores and retrieves ticket attachments on the local filesystem outside web-accessible static roots.
/// </summary>
public sealed class LocalFileStorageService(IOptions<StorageOptions> storageOptions) : IFileStorageService
{
    private readonly string _rootDirectory = ResolveRootPath(storageOptions.Value.AttachmentsRootPath);

    public async Task<string> SaveAsync(
        string folderName,
        string storedFileName,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var safeFolder = Path.GetFileName(folderName);
        var safeFileName = Path.GetFileName(storedFileName);
        var relativePath = Path.Combine(safeFolder, safeFileName);
        var fullPath = GetSafeFullPath(relativePath);

        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);

        await using var fileStream = new FileStream(
            fullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await content.CopyToAsync(fileStream, cancellationToken);

        return relativePath.Replace('\\', '/');
    }

    public Task<Stream?> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var fullPath = GetSafeFullPath(relativePath);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);

        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var fullPath = GetSafeFullPath(relativePath);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    private string GetSafeFullPath(string relativePath)
    {
        var normalizedRelative = relativePath.Replace('/', Path.DirectorySeparatorChar);
        var combined = Path.GetFullPath(Path.Combine(_rootDirectory, normalizedRelative));
        var rootWithSeparator = _rootDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? _rootDirectory
            : _rootDirectory + Path.DirectorySeparatorChar;

        if (!combined.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Invalid storage path.");
        }

        return combined;
    }

    private static string ResolveRootPath(string configuredPath)
    {
        var path = string.IsNullOrWhiteSpace(configuredPath) ? "Storage/Attachments" : configuredPath;
        return Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
    }
}
