using System.ComponentModel.DataAnnotations;
using Helpdesk.Application.Common;

namespace Helpdesk.Application.Features.Users.DTOs
{
    // An admin creates a user and chooses the role. (Self sign-up always creates an Employee.)
    public class CreateUserRequestDto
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

        public Guid RoleId { get; set; }

        public Guid DepartmentId { get; set; }
    }
}
