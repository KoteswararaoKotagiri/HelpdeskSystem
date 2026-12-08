using Helpdesk.Application.Features.Dashboard.DTOs;

namespace Helpdesk.Application.Interfaces
{
    public interface IDashboardService
    {
        Task<DashboardStatsDto> GetStatsAsync();

        Task<DashboardChartsDto> GetChartsAsync();

        Task<IReadOnlyList<ActivityItemDto>> GetRecentActivityAsync(int count = 20);

        Task<IReadOnlyList<RecentTicketDto>> GetRecentTicketsAsync(int count = 10);

        // Counts of users, master data and tickets for the admin overview screen.
        Task<AdminOverviewDto> GetAdminOverviewAsync();
    }
}
