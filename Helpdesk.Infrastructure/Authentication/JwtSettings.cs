namespace Helpdesk.Infrastructure.Authentication
{

    public class JwtSettings
    {
        // Signing key, at least 32 characters. Never stored in appsettings.json:
        // user-secrets in development, the JwtSettings__Key environment variable in production.
        public string Key { get; set; } = string.Empty;

        public string Issuer { get; set; } = string.Empty;

        public string Audience { get; set; } = string.Empty;

        public int ExpiryMinutes { get; set; } = 60;
    }
}
