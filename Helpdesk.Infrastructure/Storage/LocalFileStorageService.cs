using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Helpdesk.Infrastructure.Storage
{

    // Uploads are kept in App_Data, outside wwwroot, so the web server never hands them out
    // as static files. The only way to read one is the ticket download endpoint, which checks
    // that the user may see the ticket. (Hangfire:Cleanup:UploadsPath points at the same folder.)
    public class LocalFileStorageService : IFileStorageService
    {
        private readonly string _uploadsFolder;

        public LocalFileStorageService(
            IWebHostEnvironment environment)
        {
            _uploadsFolder = Path.Combine(
                environment.ContentRootPath,
                "App_Data",
                "uploads",
                "tickets");
        }

        public async Task<(string StoredFileName, string FilePath)>
            SaveFileAsync(IFormFile file)
        {
            Directory.CreateDirectory(_uploadsFolder);

            var storedFileName =
                $"{Guid.NewGuid()}{Path.GetExtension(file.FileName).ToLowerInvariant()}";

            var fullPath = Path.Combine(
                _uploadsFolder,
                storedFileName);

            using var stream = new FileStream(
                fullPath,
                FileMode.Create);

            await file.CopyToAsync(stream);

            var relativePath =
                $"uploads/tickets/{storedFileName}";

            return (storedFileName, relativePath);
        }

        public string? GetPhysicalPath(string storedFileName)
        {
            // GetFileName drops any folder part, so a stored name can never point outside the uploads folder.
            var fullPath = Path.Combine(
                _uploadsFolder,
                Path.GetFileName(storedFileName));

            return File.Exists(fullPath) ? fullPath : null;
        }
    }
}
