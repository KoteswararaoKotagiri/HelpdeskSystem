namespace Helpdesk.Application.Features.AuditLogs.DTOs
{
    public class AuditLogDto
    {
        public Guid Id { get; set; }

        public Guid UserId { get; set; }

        public string UserName { get; set; } = string.Empty;

        public string Action { get; set; } = string.Empty;

        public string EntityName { get; set; } = string.Empty;

        public Guid EntityId { get; set; }

        // Something a person can recognise the record by. For tickets this is the ticket number.
        public string EntityLabel { get; set; } = string.Empty;

        // What happened, in plain words.
        public string Description { get; set; } = string.Empty;

        public DateTime CreatedOn { get; set; }
    }
}
