namespace Helpdesk.Application.Features.Tickets.DTOs
{
    // One line of a ticket's history: who did what, and when.
    public class TicketHistoryItemDto
    {
        public Guid Id { get; set; }

        public string Action { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string UserName { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }

    // A person a ticket can be assigned to.
    public class AssigneeDto
    {
        public Guid Id { get; set; }

        public string FullName { get; set; } = string.Empty;
    }
}
