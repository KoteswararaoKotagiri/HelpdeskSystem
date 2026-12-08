using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Tickets;

namespace Helpdesk.Persistence.Services
{
    public static class TicketQueryExtensions
    {
        // The single rule for who can see which tickets. Used by the ticket, dashboard and SLA services.
        //   Admin            - every ticket
        //   Support Engineer - tickets assigned to them, unassigned tickets, and tickets they raised
        //   anyone else      - only the tickets they raised
        public static IQueryable<Ticket> VisibleTo(this IQueryable<Ticket> tickets, ICurrentUserService user)
        {
            // Background jobs (no web request) work on all tickets.
            if (user.IsBackground)
            {
                return tickets;
            }

            if (user.UserIdOrNull is not { } userId)
            {
                return tickets.Where(t => false);
            }

            return user.Role switch
            {
                RoleNames.Admin => tickets,
                RoleNames.SupportEngineer => tickets.Where(t =>
                    t.AssignedToUserId == userId ||
                    t.AssignedToUserId == null ||
                    t.CreatedByUserId == userId),
                _ => tickets.Where(t => t.CreatedByUserId == userId)
            };
        }
    }
}
