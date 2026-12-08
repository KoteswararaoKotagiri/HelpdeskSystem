using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Application.Features.Auth.DTOs
{
    public class LoginRequestDto
    {
        [Required]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string Password { get; set; } = string.Empty;
    }
}
