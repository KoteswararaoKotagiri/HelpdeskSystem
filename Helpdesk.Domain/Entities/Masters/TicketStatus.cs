using Helpdesk.Domain.Common;

namespace Helpdesk.Domain.Entities.Masters
{
    public class TicketStatus : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        // Fixed identifier. The five built-in codes are in TicketStatusCodes.
        public string Code { get; set; } = string.Empty;

        // Colour of the status chip on the screens, e.g. "#2196f3".
        public string Color { get; set; } = string.Empty;

        public int Sequence { get; set; }

        // True when the status counts as finished (Resolved, Closed).
        public bool IsClosed { get; set; }
    }
}
