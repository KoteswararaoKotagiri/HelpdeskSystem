using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Identity;
using Helpdesk.Domain.Entities.Masters;

namespace Helpdesk.Domain.Entities.Tickets
{
    public class Ticket : BaseEntity
    {
        public string TicketNumber { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public Guid StatusId { get; set; }

        public Guid PriorityId { get; set; }

        public Guid CategoryId { get; set; }

        public Guid CreatedByUserId { get; set; }

        public Guid? AssignedToUserId { get; set; }

        // Resolution deadline, fixed when the ticket is created (from the priority's SLA hours).
        public DateTime? DueDate { get; set; }

        // When the ticket reached a finished status (Resolved / Closed). Cleared when it is reopened.
        public DateTime? ResolvedOn { get; set; }

        public TicketStatus Status { get; set; } = null!;

        public TicketPriority Priority { get; set; } = null!;

        public TicketCategory Category { get; set; } = null!;

        public User CreatedByUser { get; set; } = null!;

        public User? AssignedToUser { get; set; }

        public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();

        public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
    }
}
