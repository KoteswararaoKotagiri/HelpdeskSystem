namespace Helpdesk.Domain.Common
{
    // The one place for the names and codes of the built-in roles, ticket statuses and priorities,
    // and for the ticket history actions. The seed data (DbInitializer) creates these rows, and the
    // admin screens do not allow the built-in roles and statuses to be deleted, so the code can rely on them.
    // Everything else (extra statuses, priorities, categories, departments, roles) is plain master data.
    public static class RoleNames
    {
        public const string Admin = "Admin";
        public const string SupportEngineer = "Support Engineer";
        public const string Employee = "Employee";

        // For [Authorize(Roles = ...)]: anyone who works on tickets.
        public const string Staff = Admin + "," + SupportEngineer;
    }

    public static class RoleCodes
    {
        public const string Admin = "ADMIN";
        public const string SupportEngineer = "SUPPORT_ENGINEER";
        public const string Employee = "EMPLOYEE";

        public static readonly string[] System = { Admin, SupportEngineer, Employee };
    }

    public static class TicketStatusCodes
    {
        public const string Open = "OPEN";
        public const string Assigned = "ASSIGNED";
        public const string InProgress = "IN_PROGRESS";
        public const string Resolved = "RESOLVED";
        public const string Closed = "CLOSED";

        public static readonly string[] System = { Open, Assigned, InProgress, Resolved, Closed };
    }

    public static class TicketPriorityCodes
    {
        public const string Low = "LOW";
        public const string Medium = "MEDIUM";
        public const string High = "HIGH";
        public const string Critical = "CRITICAL";
    }

    // Action text stored in AuditLogs for ticket history rows (EntityName = "Ticket").
    public static class TicketActions
    {
        public const string EntityName = "Ticket";

        public const string Created = "Ticket Created";
        public const string Assigned = "Ticket Assigned";
        public const string StatusChanged = "Status Changed";
        public const string CommentAdded = "Comment Added";
        public const string InternalNoteAdded = "Internal Note Added";
        public const string AttachmentUploaded = "Attachment Uploaded";
    }
}
