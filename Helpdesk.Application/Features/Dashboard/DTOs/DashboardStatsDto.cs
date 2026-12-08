namespace Helpdesk.Application.Features.Dashboard.DTOs
{
    public class DashboardStatsDto
    {
        public int TotalTickets { get; set; }

        // Not finished yet: every status that is not Resolved or Closed.
        public int ActiveTickets { get; set; }

        // Active tickets nobody has picked up.
        public int UnassignedTickets { get; set; }

        public int OpenTickets { get; set; }

        public int AssignedTickets { get; set; }

        public int InProgressTickets { get; set; }

        public int ResolvedTickets { get; set; }

        public int ClosedTickets { get; set; }

        public int CriticalTickets { get; set; }

        public int SlaBreaches { get; set; }
    }
}
