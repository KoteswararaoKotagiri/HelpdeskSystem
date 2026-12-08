using Helpdesk.Domain.Common;

namespace Helpdesk.Domain.Entities.Masters
{
    public class TicketPriority : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        // Colour of the priority chip on the screens, e.g. "#d94141".
        public string Color { get; set; } = string.Empty;

        // Hours allowed to resolve a ticket of this priority. Sets the ticket's due date.
        public int SlaHours { get; set; }

        public int SortOrder { get; set; }
    }
}
