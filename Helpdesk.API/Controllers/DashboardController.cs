using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.API.Controllers
{
    // Dashboard figures. Every number covers only the tickets the signed-in user may see
    // (the same rule as the ticket list), except the admin overview, which is for admins only.
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;

        public DashboardController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        [HttpGet("stats")]
        public async Task<IActionResult> GetStats()
        {
            return Ok(await _dashboardService.GetStatsAsync());
        }

        [HttpGet("charts")]
        public async Task<IActionResult> GetCharts()
        {
            return Ok(await _dashboardService.GetChartsAsync());
        }

        [HttpGet("activity")]
        public async Task<IActionResult> GetActivity()
        {
            return Ok(await _dashboardService.GetRecentActivityAsync());
        }

        [HttpGet("recent-tickets")]
        public async Task<IActionResult> GetRecentTickets()
        {
            return Ok(await _dashboardService.GetRecentTicketsAsync());
        }

        [HttpGet("admin-overview")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> GetAdminOverview()
        {
            return Ok(await _dashboardService.GetAdminOverviewAsync());
        }
    }
}
