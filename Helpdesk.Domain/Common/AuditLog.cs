using System;

namespace Helpdesk.Domain.Common
{
    // One recorded action. Ticket history rows use EntityName = "Ticket" and the actions in TicketActions.
    public class AuditLog : BaseEntity
    {
        public string EntityName { get; set; } = string.Empty;

        public Guid EntityId { get; set; }

        public string Action { get; set; } = string.Empty;

        // Plain-text description of what happened, e.g. "Status changed from Assigned to In Progress."
        public string Changes { get; set; } = string.Empty;

        public Guid PerformedByUserId { get; set; }
    }
}
