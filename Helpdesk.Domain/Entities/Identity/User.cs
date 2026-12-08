using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Masters;

namespace Helpdesk.Domain.Entities.Identity
{
    public class User : BaseEntity
    {
        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        // Always stored trimmed and in lower case.
        public string Email { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public Guid RoleId { get; set; }

        public Guid DepartmentId { get; set; }

        public bool IsActive { get; set; }

        public DateTime? LastLoginAt { get; set; }

        public Role Role { get; set; } = null!;

        public Department Department { get; set; } = null!;
    }
}
