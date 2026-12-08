namespace Helpdesk.Application.Configuration
{
    // Bound from the "Uploads" section of appsettings.json. Change the file to change the rules;
    // the screens read the same values from GET /api/settings/client.
    public class UploadSettings
    {
        public int MaxFileSizeMb { get; set; } = 10;

        // File extension -> content type used when the file is sent back, e.g. ".pdf" -> "application/pdf".
        // Only the types listed here can be uploaded.
        public Dictionary<string, string> AllowedTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public long MaxFileSizeBytes => MaxFileSizeMb * 1024L * 1024L;
    }
}
