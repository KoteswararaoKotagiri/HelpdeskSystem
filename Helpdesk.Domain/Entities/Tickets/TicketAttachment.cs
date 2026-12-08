using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Identity;

namespace Helpdesk.Domain.Entities.Tickets
{
    public class TicketAttachment : BaseEntity
    {
        public Guid TicketId { get; set; }

        public Ticket Ticket { get; set; } = null!;

        public string OriginalFileName { get; set; } = string.Empty;

        public string StoredFileName { get; set; } = string.Empty;

        public string FilePath { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;

        public long FileSize { get; set; }

        public Guid UploadedByUserId { get; set; }

        public User UploadedByUser { get; set; } = null!;
    }
}
