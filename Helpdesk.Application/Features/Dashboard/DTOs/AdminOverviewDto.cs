namespace Helpdesk.Application.Features.Dashboard.DTOs
{
    // The numbers on the admin overview screen. Every value is counted in the database.
    public class AdminOverviewDto
    {
        public int TotalUsers { get; set; }

        public int ActiveUsers { get; set; }

        // One entry per role, e.g. { "Employee", 12 }.
        public List<ChartPointDto> UsersByRole { get; set; } = new();

        public int Roles { get; set; }

        public int Departments { get; set; }

        public int Categories { get; set; }

        public int Priorities { get; set; }

        public int Statuses { get; set; }

        public int TotalTickets { get; set; }

        public int ActiveTickets { get; set; }

        public int UnassignedTickets { get; set; }

        public int OverdueTickets { get; set; }
    }
}
