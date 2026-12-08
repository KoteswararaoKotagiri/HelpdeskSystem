using Helpdesk.Application.Features.Dashboard.DTOs;
using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Tickets;
using Helpdesk.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Persistence.Services
{
    // Read-only aggregation queries for the dashboard. Kept in the Persistence layer because
    // it works directly against HelpdeskDbContext; the contract (IDashboardService) lives in
    // the Application layer, matching the existing IJwtService / ICurrentUserService pattern.
    public class DashboardService : IDashboardService
    {
        private readonly HelpdeskDbContext _context;
        private readonly ICurrentUserService _currentUser;

        public DashboardService(HelpdeskDbContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        // Every figure covers only the tickets the signed-in user may see:
        // an Employee gets numbers for their own tickets, an Admin for all of them.
        private IQueryable<Ticket> VisibleTickets => _context.Tickets.VisibleTo(_currentUser);

        public async Task<DashboardStatsDto> GetStatsAsync()
        {
            // One grouped query for all status counts, then map by code in memory.
            var statusCounts = await VisibleTickets
                .GroupBy(t => t.Status.Code)
                .Select(g => new { Code = g.Key, Count = g.Count() })
                .ToListAsync();

            int CountFor(string code) =>
                statusCounts.FirstOrDefault(x => x.Code == code)?.Count ?? 0;

            var criticalTickets = await VisibleTickets
                .CountAsync(t => t.Priority.Code == TicketPriorityCodes.Critical);

            var activeTickets = await VisibleTickets
                .CountAsync(t => !t.Status.IsClosed);

            var unassignedTickets = await VisibleTickets
                .CountAsync(t => !t.Status.IsClosed && t.AssignedToUserId == null);

            // SLA breach: not finished and past the deadline saved on the ticket.
            var now = DateTime.UtcNow;
            var slaBreaches = await VisibleTickets
                .CountAsync(t => !t.Status.IsClosed && t.DueDate != null && t.DueDate < now);

            return new DashboardStatsDto
            {
                TotalTickets = statusCounts.Sum(x => x.Count),
                ActiveTickets = activeTickets,
                UnassignedTickets = unassignedTickets,
                OpenTickets = CountFor(TicketStatusCodes.Open),
                AssignedTickets = CountFor(TicketStatusCodes.Assigned),
                InProgressTickets = CountFor(TicketStatusCodes.InProgress),
                ResolvedTickets = CountFor(TicketStatusCodes.Resolved),
                ClosedTickets = CountFor(TicketStatusCodes.Closed),
                CriticalTickets = criticalTickets,
                SlaBreaches = slaBreaches
            };
        }

        public async Task<DashboardChartsDto> GetChartsAsync()
        {
            var byStatus = await VisibleTickets
                .GroupBy(t => new { t.Status.Name, t.Status.Color, t.Status.Sequence })
                .OrderBy(g => g.Key.Sequence)
                .Select(g => new ChartPointDto { Label = g.Key.Name, Color = g.Key.Color, Value = g.Count() })
                .ToListAsync();

            var byPriority = await VisibleTickets
                .GroupBy(t => new { t.Priority.Name, t.Priority.Color, t.Priority.SortOrder })
                .OrderBy(g => g.Key.SortOrder)
                .Select(g => new ChartPointDto { Label = g.Key.Name, Color = g.Key.Color, Value = g.Count() })
                .ToListAsync();

            // Tickets have no department of their own; group by the requester's department.
            var byDepartment = await VisibleTickets
                .GroupBy(t => t.CreatedByUser.Department.Name)
                .Select(g => new ChartPointDto { Label = g.Key, Value = g.Count() })
                .ToListAsync();

            return new DashboardChartsDto
            {
                TicketsByStatus = byStatus,
                TicketsByPriority = byPriority,
                TicketsByDepartment = byDepartment,
                WeeklyTrend = await GetWeeklyTrendAsync(),
                MonthlyTrend = await GetMonthlyTrendAsync()
            };
        }

        // Recent activity comes from the ticket history (audit log): created, assigned,
        // status changed, comment added, file added. Internal notes are hidden from non-staff.
        public async Task<IReadOnlyList<ActivityItemDto>> GetRecentActivityAsync(int count = 20)
        {
            var seesInternalNotes = _currentUser.Role is RoleNames.Admin or RoleNames.SupportEngineer;

            return await (
                from log in _context.AuditLogs
                where log.EntityName == TicketActions.EntityName
                    && (seesInternalNotes || log.Action != TicketActions.InternalNoteAdded)
                join ticket in VisibleTickets on log.EntityId equals ticket.Id
                join user in _context.Users on log.PerformedByUserId equals user.Id
                orderby log.CreatedOn descending
                select new ActivityItemDto
                {
                    ActivityType = log.Action,
                    TicketId = ticket.Id,
                    TicketNumber = ticket.TicketNumber,
                    UserName = user.FirstName + " " + user.LastName,
                    Description = log.Changes,
                    Timestamp = log.CreatedOn
                })
                .Take(count)
                .ToListAsync();
        }

        public async Task<AdminOverviewDto> GetAdminOverviewAsync()
        {
            var now = DateTime.UtcNow;

            return new AdminOverviewDto
            {
                TotalUsers = await _context.Users.CountAsync(),
                ActiveUsers = await _context.Users.CountAsync(u => u.IsActive),
                UsersByRole = await _context.Users
                    .GroupBy(u => u.Role.Name)
                    .OrderBy(g => g.Key)
                    .Select(g => new ChartPointDto { Label = g.Key, Value = g.Count() })
                    .ToListAsync(),
                Roles = await _context.Roles.CountAsync(r => !r.IsDeleted),
                Departments = await _context.Departments.CountAsync(d => !d.IsDeleted),
                Categories = await _context.TicketCategories.CountAsync(c => !c.IsDeleted),
                Priorities = await _context.TicketPriorities.CountAsync(p => !p.IsDeleted),
                Statuses = await _context.TicketStatuses.CountAsync(s => !s.IsDeleted),
                TotalTickets = await _context.Tickets.CountAsync(),
                ActiveTickets = await _context.Tickets.CountAsync(t => !t.Status.IsClosed),
                UnassignedTickets = await _context.Tickets.CountAsync(t => !t.Status.IsClosed && t.AssignedToUserId == null),
                OverdueTickets = await _context.Tickets.CountAsync(t => !t.Status.IsClosed && t.DueDate != null && t.DueDate < now)
            };
        }

        public async Task<IReadOnlyList<RecentTicketDto>> GetRecentTicketsAsync(int count = 10)
        {
            return await VisibleTickets
                .OrderByDescending(t => t.CreatedOn)
                .Take(count)
                .Select(t => new RecentTicketDto
                {
                    TicketId = t.Id,
                    TicketNumber = t.TicketNumber,
                    Title = t.Title,
                    Status = t.Status.Name,
                    StatusColor = t.Status.Color,
                    Priority = t.Priority.Name,
                    PriorityColor = t.Priority.Color,
                    Requester = t.CreatedByUser.FirstName + " " + t.CreatedByUser.LastName,
                    Assignee = t.AssignedToUser == null
                        ? null
                        : t.AssignedToUser.FirstName + " " + t.AssignedToUser.LastName,
                    CreatedDate = t.CreatedOn
                })
                .ToListAsync();
        }

        private async Task<List<ChartPointDto>> GetWeeklyTrendAsync()
        {
            // Tickets created per day for the last 7 days, zero-filled for days with no tickets.
            var weekStart = DateTime.UtcNow.Date.AddDays(-6);

            var raw = await VisibleTickets
                .Where(t => t.CreatedOn >= weekStart)
                .GroupBy(t => t.CreatedOn.Date)
                .Select(g => new { Day = g.Key, Count = g.Count() })
                .ToListAsync();

            return Enumerable.Range(0, 7)
                .Select(offset => weekStart.AddDays(offset))
                .Select(day => new ChartPointDto
                {
                    Label = day.ToString("ddd"),
                    Value = raw.FirstOrDefault(x => x.Day == day)?.Count ?? 0
                })
                .ToList();
        }

        private async Task<List<ChartPointDto>> GetMonthlyTrendAsync()
        {
            // Tickets created per month for the last 12 months, zero-filled for empty months.
            var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1)
                .AddMonths(-11);

            var raw = await VisibleTickets
                .Where(t => t.CreatedOn >= monthStart)
                .GroupBy(t => new { t.CreatedOn.Year, t.CreatedOn.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
                .ToListAsync();

            return Enumerable.Range(0, 12)
                .Select(offset => monthStart.AddMonths(offset))
                .Select(month => new ChartPointDto
                {
                    Label = month.ToString("MMM yyyy"),
                    Value = raw.FirstOrDefault(x => x.Year == month.Year && x.Month == month.Month)?.Count ?? 0
                })
                .ToList();
        }
    }
}
