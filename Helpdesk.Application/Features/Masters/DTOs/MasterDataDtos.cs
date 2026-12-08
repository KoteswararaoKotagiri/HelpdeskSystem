using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Application.Features.Masters.DTOs
{
    // Shapes for the five master lists: roles, departments, ticket statuses, priorities and categories.
    // The usage counts (UserCount / TicketCount) are filled for admins only.

    public class RoleDto
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        // Built-in role (Admin, Support Engineer, Employee): cannot be renamed, switched off or deleted.
        public bool IsSystem { get; set; }

        public int UserCount { get; set; }
    }

    public class SaveRoleRequestDto
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }

    public class DepartmentDto
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public bool IsActive { get; set; }

        public int UserCount { get; set; }
    }

    public class SaveDepartmentRequestDto
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class TicketStatusDto
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;

        public int Sequence { get; set; }

        public bool IsClosed { get; set; }

        // Built-in status (Open, Assigned, In Progress, Resolved, Closed): can be renamed and recoloured, not deleted.
        public bool IsSystem { get; set; }

        public int TicketCount { get; set; }
    }

    public class SaveTicketStatusRequestDto
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Colour must look like #1a2b3c.")]
        public string Color { get; set; } = string.Empty;

        [Range(1, 1000)]
        public int Sequence { get; set; }

        public bool IsClosed { get; set; }
    }

    public class TicketPriorityDto
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;

        public int SlaHours { get; set; }

        public int SortOrder { get; set; }

        public int TicketCount { get; set; }
    }

    public class SaveTicketPriorityRequestDto
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Colour must look like #1a2b3c.")]
        public string Color { get; set; } = string.Empty;

        [Range(1, 8760, ErrorMessage = "SLA hours must be between 1 and 8760 (one year).")]
        public int SlaHours { get; set; }

        [Range(1, 1000)]
        public int SortOrder { get; set; }
    }

    public class TicketCategoryDto
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public int TicketCount { get; set; }
    }

    public class SaveTicketCategoryRequestDto
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }
    }
}
