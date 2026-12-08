namespace Helpdesk.Application.Configuration
{
    // Bound from the "PasswordPolicy" section of appsettings.json. Used for sign-up, change password
    // and admin-created users (StrongPasswordAttribute). The screens read it from GET /api/settings/client.
    public class PasswordPolicySettings
    {
        // BCrypt only reads the first 72 bytes of a password, so longer ones are refused.
        public const int MaxLength = 72;

        public int MinLength { get; set; } = 8;

        public bool RequireUppercase { get; set; } = true;

        public bool RequireLowercase { get; set; } = true;

        public bool RequireDigit { get; set; } = true;

        public bool RequireSymbol { get; set; }

        public bool IsSatisfiedBy(string password) =>
            password.Length >= MinLength &&
            password.Length <= MaxLength &&
            (!RequireUppercase || password.Any(char.IsUpper)) &&
            (!RequireLowercase || password.Any(char.IsLower)) &&
            (!RequireDigit || password.Any(char.IsDigit)) &&
            (!RequireSymbol || password.Any(c => !char.IsLetterOrDigit(c)));

        // The rule in words, e.g. "Password must be 8 to 72 characters and include an uppercase letter, a lowercase letter and a number."
        public string Describe()
        {
            var parts = new List<string>();

            if (RequireUppercase) parts.Add("an uppercase letter");
            if (RequireLowercase) parts.Add("a lowercase letter");
            if (RequireDigit) parts.Add("a number");
            if (RequireSymbol) parts.Add("a symbol");

            var rule = $"Password must be {MinLength} to {MaxLength} characters";

            return parts.Count switch
            {
                0 => rule + ".",
                1 => $"{rule} and include {parts[0]}.",
                _ => $"{rule} and include {string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}."
            };
        }
    }
}
