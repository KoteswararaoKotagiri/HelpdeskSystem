using Helpdesk.Application.Configuration;
using Helpdesk.Application.Features.Emails;
using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Helpdesk.API.Controllers
{

    // Gives the screens the settings they must show and follow (upload limits, password rule, email set-up),
    // so those values live only in appsettings.json and are never copied into the Angular code.
    [ApiController]
    [Route("api/[controller]")]
    public class SettingsController : ApiControllerBase
    {
        private readonly UploadSettings _uploads;
        private readonly PasswordPolicySettings _passwordPolicy;
        private readonly EmailSettings _email;
        private readonly IEmailSender _emailSender;
        private readonly ICurrentUserService _currentUser;

        public SettingsController(
            IOptions<UploadSettings> uploads,
            IOptions<PasswordPolicySettings> passwordPolicy,
            IOptions<EmailSettings> email,
            IEmailSender emailSender,
            ICurrentUserService currentUser)
        {
            _uploads = uploads.Value;
            _passwordPolicy = passwordPolicy.Value;
            _email = email.Value;
            _emailSender = emailSender;
            _currentUser = currentUser;
        }

        // Open to everyone: the sign-up form needs the password rule before the user has an account.
        // Nothing secret is returned.
        [HttpGet("client")]
        [AllowAnonymous]
        public IActionResult GetClientSettings()
        {
            return Ok(new
            {
                Uploads = new
                {
                    _uploads.MaxFileSizeMb,
                    AllowedExtensions = _uploads.AllowedTypes.Keys.OrderBy(extension => extension).ToArray()
                },
                PasswordPolicy = new
                {
                    _passwordPolicy.MinLength,
                    MaxLength = PasswordPolicySettings.MaxLength,
                    _passwordPolicy.RequireUppercase,
                    _passwordPolicy.RequireLowercase,
                    _passwordPolicy.RequireDigit,
                    _passwordPolicy.RequireSymbol,
                    Description = _passwordPolicy.Describe()
                }
            });
        }

        // How email is set up, for the admin screen. Passwords and API keys are never returned,
        // only whether they have been filled in.
        [HttpGet("email")]
        [Authorize(Roles = RoleNames.Admin)]
        public IActionResult GetEmailSettings()
        {
            return Ok(new
            {
                _email.Enabled,
                _email.Provider,
                _email.FromEmail,
                _email.FromName,
                SmtpHost = _email.Smtp.Host,
                SmtpPort = _email.Smtp.Port,
                SmtpEnableSsl = _email.Smtp.EnableSsl,
                SmtpUsernameSet = !string.IsNullOrWhiteSpace(_email.Smtp.Username),
                SmtpPasswordSet = !string.IsNullOrWhiteSpace(_email.Smtp.Password),
                SendGridApiKeySet = !string.IsNullOrWhiteSpace(_email.SendGrid.ApiKey)
            });
        }

        // Sends a test email to the signed-in admin, so the set-up can be checked from the screen.
        [HttpPost("email/test")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> SendTestEmail()
        {
            if (!_email.Enabled)
            {
                return Error(
                    StatusCodes.Status400BadRequest,
                    "Email is switched off. Set EmailSettings:Enabled to true in appsettings.json and restart the API.");
            }

            try
            {
                await _emailSender.SendAsync(new EmailMessage
                {
                    To = _currentUser.Email,
                    Subject = "HelpDesk test email",
                    HtmlBody = "<p>This is a test email from your HelpDesk. Email is set up correctly.</p>"
                });
            }
            catch (Exception ex)
            {
                return Error(StatusCodes.Status400BadRequest, $"The email could not be sent: {ex.Message}");
            }

            return Ok(new { message = $"Test email sent to {_currentUser.Email}." });
        }
    }
}
