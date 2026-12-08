using System.ComponentModel.DataAnnotations;
using Helpdesk.Application.Common;

namespace Helpdesk.Application.Features.Auth.DTOs
{
    // Self sign-up. There is no role here on purpose: every sign-up becomes an Employee.
    public class RegisterRequestDto
    {
        [Required]
        [StringLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StrongPassword]
        public string Password { get; set; } = string.Empty;

        public Guid DepartmentId { get; set; }
    }
}
