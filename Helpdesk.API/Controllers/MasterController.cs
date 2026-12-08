using Helpdesk.Application.Features.Masters.DTOs;
using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.API.Controllers
{

    // Master lists that fill every dropdown: roles, departments, ticket statuses, priorities, categories.
    //   GET            - any signed-in user (departments are open, the sign-up form needs them)
    //   GET ?all=true  - admin view: inactive rows and usage counts too
    //   POST/PUT/DELETE - admin only. DELETE is a soft delete.
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class MasterController : ApiControllerBase
    {
        private readonly IMasterDataService _masters;

        public MasterController(IMasterDataService masters)
        {
            _masters = masters;
        }

        private bool IsAdmin => User.IsInRole(RoleNames.Admin);

        // ---------- Roles ----------

        [HttpGet("roles")]
        public async Task<IActionResult> GetRoles([FromQuery] bool all = false)
        {
            return all && !IsAdmin ? Forbid() : Ok(await _masters.GetRolesAsync(all));
        }

        [HttpPost("roles")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> CreateRole(SaveRoleRequestDto request)
        {
            return ToResponse(await _masters.CreateRoleAsync(request));
        }

        [HttpPut("roles/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> UpdateRole(Guid id, SaveRoleRequestDto request)
        {
            return ToResponse(await _masters.UpdateRoleAsync(id, request));
        }

        [HttpDelete("roles/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> DeleteRole(Guid id)
        {
            return ToResponse(await _masters.DeleteRoleAsync(id));
        }

        // ---------- Departments ----------

        // Open to everyone: the sign-up form needs the department list before the user has an account.
        [HttpGet("departments")]
        [AllowAnonymous]
        public async Task<IActionResult> GetDepartments([FromQuery] bool all = false)
        {
            return all && !IsAdmin ? Forbid() : Ok(await _masters.GetDepartmentsAsync(all));
        }

        [HttpPost("departments")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> CreateDepartment(SaveDepartmentRequestDto request)
        {
            return ToResponse(await _masters.CreateDepartmentAsync(request));
        }

        [HttpPut("departments/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> UpdateDepartment(Guid id, SaveDepartmentRequestDto request)
        {
            return ToResponse(await _masters.UpdateDepartmentAsync(id, request));
        }

        [HttpDelete("departments/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> DeleteDepartment(Guid id)
        {
            return ToResponse(await _masters.DeleteDepartmentAsync(id));
        }

        // ---------- Ticket statuses ----------

        [HttpGet("ticket-statuses")]
        public async Task<IActionResult> GetTicketStatuses([FromQuery] bool all = false)
        {
            return all && !IsAdmin ? Forbid() : Ok(await _masters.GetStatusesAsync(all));
        }

        [HttpPost("ticket-statuses")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> CreateTicketStatus(SaveTicketStatusRequestDto request)
        {
            return ToResponse(await _masters.CreateStatusAsync(request));
        }

        [HttpPut("ticket-statuses/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> UpdateTicketStatus(Guid id, SaveTicketStatusRequestDto request)
        {
            return ToResponse(await _masters.UpdateStatusAsync(id, request));
        }

        [HttpDelete("ticket-statuses/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> DeleteTicketStatus(Guid id)
        {
            return ToResponse(await _masters.DeleteStatusAsync(id));
        }

        // ---------- Ticket priorities ----------

        [HttpGet("ticket-priorities")]
        public async Task<IActionResult> GetTicketPriorities([FromQuery] bool all = false)
        {
            return all && !IsAdmin ? Forbid() : Ok(await _masters.GetPrioritiesAsync(all));
        }

        [HttpPost("ticket-priorities")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> CreateTicketPriority(SaveTicketPriorityRequestDto request)
        {
            return ToResponse(await _masters.CreatePriorityAsync(request));
        }

        [HttpPut("ticket-priorities/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> UpdateTicketPriority(Guid id, SaveTicketPriorityRequestDto request)
        {
            return ToResponse(await _masters.UpdatePriorityAsync(id, request));
        }

        [HttpDelete("ticket-priorities/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> DeleteTicketPriority(Guid id)
        {
            return ToResponse(await _masters.DeletePriorityAsync(id));
        }

        // ---------- Ticket categories ----------

        [HttpGet("ticket-categories")]
        public async Task<IActionResult> GetTicketCategories([FromQuery] bool all = false)
        {
            return all && !IsAdmin ? Forbid() : Ok(await _masters.GetCategoriesAsync(all));
        }

        [HttpPost("ticket-categories")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> CreateTicketCategory(SaveTicketCategoryRequestDto request)
        {
            return ToResponse(await _masters.CreateCategoryAsync(request));
        }

        [HttpPut("ticket-categories/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> UpdateTicketCategory(Guid id, SaveTicketCategoryRequestDto request)
        {
            return ToResponse(await _masters.UpdateCategoryAsync(id, request));
        }

        [HttpDelete("ticket-categories/{id:guid}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> DeleteTicketCategory(Guid id)
        {
            return ToResponse(await _masters.DeleteCategoryAsync(id));
        }
    }
}
