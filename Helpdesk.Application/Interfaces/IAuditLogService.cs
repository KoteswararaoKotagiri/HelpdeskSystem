using Helpdesk.Application.Common;
using Helpdesk.Application.Features.AuditLogs.DTOs;

namespace Helpdesk.Application.Interfaces
{
    public interface IAuditLogService
    {
        Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQueryDto query);

        // The action names that exist in the log, for the filter dropdown.
        Task<IReadOnlyList<string>> GetActionsAsync();
    }
}
