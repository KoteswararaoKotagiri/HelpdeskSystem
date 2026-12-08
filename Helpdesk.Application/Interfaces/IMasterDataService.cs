using Helpdesk.Application.Common;
using Helpdesk.Application.Features.Masters.DTOs;

namespace Helpdesk.Application.Interfaces
{
    // Master lists that fill the dropdowns: roles, departments, ticket statuses, priorities and categories.
    //   forAdmin = false : what a dropdown needs (active rows only, no usage counts)
    //   forAdmin = true  : everything that is not deleted, with usage counts, for the admin screens
    // Delete is a soft delete: the row is hidden but old tickets and users still show its name.
    public interface IMasterDataService
    {
        Task<IReadOnlyList<RoleDto>> GetRolesAsync(bool forAdmin);
        Task<Result<RoleDto>> CreateRoleAsync(SaveRoleRequestDto request);
        Task<Result<RoleDto>> UpdateRoleAsync(Guid id, SaveRoleRequestDto request);
        Task<Result> DeleteRoleAsync(Guid id);

        Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(bool forAdmin);
        Task<Result<DepartmentDto>> CreateDepartmentAsync(SaveDepartmentRequestDto request);
        Task<Result<DepartmentDto>> UpdateDepartmentAsync(Guid id, SaveDepartmentRequestDto request);
        Task<Result> DeleteDepartmentAsync(Guid id);

        Task<IReadOnlyList<TicketStatusDto>> GetStatusesAsync(bool forAdmin);
        Task<Result<TicketStatusDto>> CreateStatusAsync(SaveTicketStatusRequestDto request);
        Task<Result<TicketStatusDto>> UpdateStatusAsync(Guid id, SaveTicketStatusRequestDto request);
        Task<Result> DeleteStatusAsync(Guid id);

        Task<IReadOnlyList<TicketPriorityDto>> GetPrioritiesAsync(bool forAdmin);
        Task<Result<TicketPriorityDto>> CreatePriorityAsync(SaveTicketPriorityRequestDto request);
        Task<Result<TicketPriorityDto>> UpdatePriorityAsync(Guid id, SaveTicketPriorityRequestDto request);
        Task<Result> DeletePriorityAsync(Guid id);

        Task<IReadOnlyList<TicketCategoryDto>> GetCategoriesAsync(bool forAdmin);
        Task<Result<TicketCategoryDto>> CreateCategoryAsync(SaveTicketCategoryRequestDto request);
        Task<Result<TicketCategoryDto>> UpdateCategoryAsync(Guid id, SaveTicketCategoryRequestDto request);
        Task<Result> DeleteCategoryAsync(Guid id);
    }
}
