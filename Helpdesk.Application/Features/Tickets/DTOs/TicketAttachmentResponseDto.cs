namespace Helpdesk.Application.Features.Tickets.DTOs
{
    public class TicketAttachmentResponseDto
    {
        public Guid Id { get; set; }

        public Guid TicketId { get; set; }

        public string FileName { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;

        public long FileSize { get; set; }

        public string UploadedByName { get; set; } = string.Empty;

        public DateTime UploadedAt { get; set; }
    }

    // What the download endpoint needs to send a stored file back.
    public class AttachmentFileDto
    {
        public string StoredFileName { get; set; } = string.Empty;

        public string FileName { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;
    }
}
