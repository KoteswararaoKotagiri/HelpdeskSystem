namespace Helpdesk.Application.Features.Tickets.DTOs
{
    public class TicketCommentResponseDto
    {
        public Guid Id { get; set; }

        public Guid TicketId { get; set; }

        public string Body { get; set; } = string.Empty;

        public string AuthorName { get; set; } = string.Empty;

        public string AuthorRole { get; set; } = string.Empty;

        public bool IsInternal { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
