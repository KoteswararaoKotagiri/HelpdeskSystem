using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Application.Features.Tickets.DTOs
{
    public class GetTicketsRequestDto
    {
        [StringLength(100)]
        public string? Search { get; set; }

        public Guid? StatusId { get; set; }

        public Guid? PriorityId { get; set; }

        // Only tickets assigned to the signed-in user.
        public bool AssignedToMe { get; set; }

        // Only tickets nobody has picked up yet.
        public bool Unassigned { get; set; }

        [Range(1, int.MaxValue)]
        public int PageNumber { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 10;
    }
}
