using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Application.Features.AuditLogs.DTOs
{
    public class AuditLogQueryDto
    {
        [Range(1, int.MaxValue)]
        public int PageNumber { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 20;

        // Free-text match against action, entity name and description.
        [StringLength(100)]
        public string? Search { get; set; }

        public Guid? UserId { get; set; }

        public string? Action { get; set; }

        public string? EntityName { get; set; }

        public DateTime? FromDate { get; set; }

        public DateTime? ToDate { get; set; }
    }
}
