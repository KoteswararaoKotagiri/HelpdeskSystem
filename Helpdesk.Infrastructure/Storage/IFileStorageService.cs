using Microsoft.AspNetCore.Http;

namespace Helpdesk.Infrastructure.Storage
{
    public interface IFileStorageService
    {
        // Saves an upload outside the web root. Returns the generated file name and its relative path.
        Task<(string StoredFileName, string FilePath)>
            SaveFileAsync(IFormFile file);

        // Full path of a stored file, or null when the file is missing on disk.
        string? GetPhysicalPath(string storedFileName);
    }
}
