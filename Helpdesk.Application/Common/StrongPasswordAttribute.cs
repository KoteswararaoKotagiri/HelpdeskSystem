using System.ComponentModel.DataAnnotations;
using Helpdesk.Application.Configuration;
using Microsoft.Extensions.Options;

namespace Helpdesk.Application.Common
{
    // Checks a password against the policy in appsettings.json ("PasswordPolicy").
    // Used for sign-up, change password and admin-created users.
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class StrongPasswordAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            // Null is left to [Required], like the built-in attributes do.
            if (value is null)
            {
                return ValidationResult.Success;
            }

            var policy =
                (validationContext.GetService(typeof(IOptions<PasswordPolicySettings>)) as IOptions<PasswordPolicySettings>)?.Value
                ?? new PasswordPolicySettings();

            if (value is string password && policy.IsSatisfiedBy(password))
            {
                return ValidationResult.Success;
            }

            return new ValidationResult(
                policy.Describe(),
                validationContext.MemberName is null ? null : new[] { validationContext.MemberName });
        }
    }
}
