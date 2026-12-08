using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Application.Features.Tickets.DTOs
{
    public class TicketRequestDto
    {
        [Required]
        [StringLength(200, MinimumLength = 3)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(4000)]
        public string Description { get; set; } = string.Empty;

        public Guid PriorityId { get; set; }

        public Guid CategoryId { get; set; }
    }
}
