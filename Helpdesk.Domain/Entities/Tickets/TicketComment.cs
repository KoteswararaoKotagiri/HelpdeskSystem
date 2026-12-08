using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Identity;

namespace Helpdesk.Domain.Entities.Tickets
{
    public class TicketComment : BaseEntity
    {
        public Guid TicketId { get; set; }

        public Ticket Ticket { get; set; } = null!;

        public Guid UserId { get; set; }

        public User User { get; set; } = null!;

        public string Comment { get; set; } = string.Empty;

        // Internal notes are seen by support staff only, never by the requester.
        public bool IsInternal { get; set; }
    }
}
