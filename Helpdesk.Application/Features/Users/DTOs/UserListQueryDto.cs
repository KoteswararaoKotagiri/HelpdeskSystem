using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Application.Features.Users.DTOs
{
    public class UserListQueryDto
    {
        [Range(1, int.MaxValue)]
        public int PageNumber { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 10;

        [StringLength(100)]
        public string? Search { get; set; }

        public Guid? RoleId { get; set; }

        public Guid? DepartmentId { get; set; }

        public bool? IsActive { get; set; }

        // "name" or "createdDate" (defaults to newest first).
        public string? SortBy { get; set; }

        public bool SortDescending { get; set; }
    }
}
