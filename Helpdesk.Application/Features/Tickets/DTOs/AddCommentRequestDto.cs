using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Application.Features.Tickets.DTOs
{
    public class AddCommentRequestDto
    {
        [Required]
        [StringLength(4000)]
        public string Body { get; set; } = string.Empty;

        public bool IsInternal { get; set; }
    }
}
