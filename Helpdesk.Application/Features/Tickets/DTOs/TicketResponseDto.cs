namespace Helpdesk.Application.Features.Tickets.DTOs
{
    // One shape for both the ticket list and the ticket details screen.
    // CanAssign and AllowedNextStatuses are only filled when a single ticket is loaded.
    public class TicketResponseDto
    {
        public Guid Id { get; set; }

        public string TicketNumber { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public Guid StatusId { get; set; }

        public string StatusName { get; set; } = string.Empty;

        public string StatusCode { get; set; } = string.Empty;

        // Chip colour from the status master data.
        public string StatusColor { get; set; } = string.Empty;

        // True when the status counts as finished (Resolved or Closed).
        public bool IsClosed { get; set; }

        public Guid PriorityId { get; set; }

        public string PriorityName { get; set; } = string.Empty;

        // Chip colour from the priority master data.
        public string PriorityColor { get; set; } = string.Empty;

        public Guid CategoryId { get; set; }

        public string CategoryName { get; set; } = string.Empty;

        public Guid RequesterId { get; set; }

        public string RequesterName { get; set; } = string.Empty;

        // The requester's department (tickets have no department of their own).
        public string DepartmentName { get; set; } = string.Empty;

        public Guid? AssignedToUserId { get; set; }

        public string? AssigneeName { get; set; }

        public int CommentCount { get; set; }

        public int AttachmentCount { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public DateTime? DueDate { get; set; }

        public DateTime? ResolvedOn { get; set; }

        // SLA state worked out by the server: "OnTrack", "AtRisk", "Breached" or "Met" (see SlaStatus).
        // Empty when the ticket has no due date.
        public string SlaStatus { get; set; } = string.Empty;

        // How much of the time between "raised" and "due" has been used, 0 to 100.
        public double SlaPercent { get; set; }

        // What the signed-in user may do with this ticket right now.
        public bool CanAssign { get; set; }

        // False once the ticket is closed: no more comments or files.
        public bool CanComment { get; set; }

        public IReadOnlyList<StatusOptionDto> AllowedNextStatuses { get; set; } = new List<StatusOptionDto>();
    }

    // A status the signed-in user may move the ticket to next.
    public class StatusOptionDto
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;

        // True for the last status of the flow (Closed): nothing can change after it.
        public bool IsFinal { get; set; }
    }
}
