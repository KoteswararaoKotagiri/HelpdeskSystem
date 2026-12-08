using System.Text.RegularExpressions;
using Helpdesk.Application.Common;
using Helpdesk.Application.Features.Masters.DTOs;
using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Masters;
using Helpdesk.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Persistence.Services
{
    // Add / edit / delete for the five master lists. Contract: IMasterDataService (Application).
    // Delete is always a soft delete (IsDeleted = true), so old tickets and users keep showing the name.
    public class MasterDataService : IMasterDataService
    {
        private readonly HelpdeskDbContext _context;

        public MasterDataService(HelpdeskDbContext context)
        {
            _context = context;
        }

        // ---------- Roles ----------

        public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(bool forAdmin)
        {
            var roles = await _context.Roles
                .Where(r => !r.IsDeleted && (forAdmin || r.IsActive))
                .OrderBy(r => r.Name)
                .Select(r => new RoleDto
                {
                    Id = r.Id,
                    Name = r.Name,
                    Code = r.Code,
                    IsActive = r.IsActive,
                    UserCount = forAdmin ? _context.Users.Count(u => u.RoleId == r.Id) : 0
                })
                .ToListAsync();

            foreach (var role in roles)
            {
                role.IsSystem = RoleCodes.System.Contains(role.Code);
            }

            return roles;
        }

        public async Task<Result<RoleDto>> CreateRoleAsync(SaveRoleRequestDto request)
        {
            var name = request.Name.Trim();

            if (await _context.Roles.AnyAsync(r => !r.IsDeleted && r.Name == name))
            {
                return Result<RoleDto>.Conflict($"A role named \"{name}\" already exists.");
            }

            var role = new Role
            {
                Id = Guid.NewGuid(),
                Name = name,
                Code = await UniqueCodeAsync(name, code => _context.Roles.AnyAsync(r => !r.IsDeleted && r.Code == code)),
                IsActive = request.IsActive
            };

            _context.Roles.Add(role);
            await _context.SaveChangesAsync();

            return Result<RoleDto>.Success(new RoleDto { Id = role.Id, Name = role.Name, Code = role.Code, IsActive = role.IsActive });
        }

        public async Task<Result<RoleDto>> UpdateRoleAsync(Guid id, SaveRoleRequestDto request)
        {
            var role = await _context.Roles.FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted);

            if (role is null)
            {
                return Result<RoleDto>.NotFound("Role not found.");
            }

            var name = request.Name.Trim();
            var isSystem = RoleCodes.System.Contains(role.Code);

            // The sign-in token and the access rules use the names of the built-in roles.
            if (isSystem && (name != role.Name || !request.IsActive))
            {
                return Result<RoleDto>.Invalid("The built-in roles cannot be renamed or switched off.");
            }

            if (await _context.Roles.AnyAsync(r => !r.IsDeleted && r.Id != id && r.Name == name))
            {
                return Result<RoleDto>.Conflict($"A role named \"{name}\" already exists.");
            }

            role.Name = name;
            role.IsActive = request.IsActive;
            await _context.SaveChangesAsync();

            return Result<RoleDto>.Success(new RoleDto
            {
                Id = role.Id,
                Name = role.Name,
                Code = role.Code,
                IsActive = role.IsActive,
                IsSystem = isSystem,
                UserCount = await _context.Users.CountAsync(u => u.RoleId == role.Id)
            });
        }

        public async Task<Result> DeleteRoleAsync(Guid id)
        {
            var role = await _context.Roles.FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted);

            if (role is null)
            {
                return Result.NotFound("Role not found.");
            }

            if (RoleCodes.System.Contains(role.Code))
            {
                return Result.Invalid("The built-in roles cannot be deleted.");
            }

            var users = await _context.Users.CountAsync(u => u.RoleId == id);

            if (users > 0)
            {
                return Result.Invalid($"{users} user(s) have this role. Give them another role first.");
            }

            role.IsDeleted = true;
            role.IsActive = false;
            await _context.SaveChangesAsync();

            return Result.Success();
        }

        // ---------- Departments ----------

        public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(bool forAdmin)
        {
            return await _context.Departments
                .Where(d => !d.IsDeleted && (forAdmin || d.IsActive))
                .OrderBy(d => d.Name)
                .Select(d => new DepartmentDto
                {
                    Id = d.Id,
                    Name = d.Name,
                    Description = d.Description,
                    IsActive = d.IsActive,
                    UserCount = forAdmin ? _context.Users.Count(u => u.DepartmentId == d.Id) : 0
                })
                .ToListAsync();
        }

        public async Task<Result<DepartmentDto>> CreateDepartmentAsync(SaveDepartmentRequestDto request)
        {
            var name = request.Name.Trim();

            if (await _context.Departments.AnyAsync(d => !d.IsDeleted && d.Name == name))
            {
                return Result<DepartmentDto>.Conflict($"A department named \"{name}\" already exists.");
            }

            var department = new Department
            {
                Id = Guid.NewGuid(),
                Name = name,
                Description = Clean(request.Description),
                IsActive = request.IsActive
            };

            _context.Departments.Add(department);
            await _context.SaveChangesAsync();

            return Result<DepartmentDto>.Success(ToDto(department, 0));
        }

        public async Task<Result<DepartmentDto>> UpdateDepartmentAsync(Guid id, SaveDepartmentRequestDto request)
        {
            var department = await _context.Departments.FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

            if (department is null)
            {
                return Result<DepartmentDto>.NotFound("Department not found.");
            }

            var name = request.Name.Trim();

            if (await _context.Departments.AnyAsync(d => !d.IsDeleted && d.Id != id && d.Name == name))
            {
                return Result<DepartmentDto>.Conflict($"A department named \"{name}\" already exists.");
            }

            department.Name = name;
            department.Description = Clean(request.Description);
            department.IsActive = request.IsActive;
            await _context.SaveChangesAsync();

            return Result<DepartmentDto>.Success(
                ToDto(department, await _context.Users.CountAsync(u => u.DepartmentId == id)));
        }

        public async Task<Result> DeleteDepartmentAsync(Guid id)
        {
            var department = await _context.Departments.FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

            if (department is null)
            {
                return Result.NotFound("Department not found.");
            }

            var users = await _context.Users.CountAsync(u => u.DepartmentId == id && u.IsActive);

            if (users > 0)
            {
                return Result.Invalid($"{users} active user(s) are in this department. Move them first.");
            }

            department.IsDeleted = true;
            department.IsActive = false;
            await _context.SaveChangesAsync();

            return Result.Success();
        }

        private static DepartmentDto ToDto(Department department, int userCount) => new()
        {
            Id = department.Id,
            Name = department.Name,
            Description = department.Description,
            IsActive = department.IsActive,
            UserCount = userCount
        };

        // ---------- Ticket statuses ----------

        public async Task<IReadOnlyList<TicketStatusDto>> GetStatusesAsync(bool forAdmin)
        {
            var statuses = await _context.TicketStatuses
                .Where(s => !s.IsDeleted)
                .OrderBy(s => s.Sequence)
                .ThenBy(s => s.Name)
                .Select(s => new TicketStatusDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    Code = s.Code,
                    Color = s.Color,
                    Sequence = s.Sequence,
                    IsClosed = s.IsClosed,
                    TicketCount = forAdmin ? _context.Tickets.Count(t => t.StatusId == s.Id) : 0
                })
                .ToListAsync();

            foreach (var status in statuses)
            {
                status.IsSystem = TicketStatusCodes.System.Contains(status.Code);
            }

            return statuses;
        }

        public async Task<Result<TicketStatusDto>> CreateStatusAsync(SaveTicketStatusRequestDto request)
        {
            var name = request.Name.Trim();

            if (await _context.TicketStatuses.AnyAsync(s => !s.IsDeleted && s.Name == name))
            {
                return Result<TicketStatusDto>.Conflict($"A status named \"{name}\" already exists.");
            }

            var status = new TicketStatus
            {
                Id = Guid.NewGuid(),
                Name = name,
                Code = await UniqueCodeAsync(name, code => _context.TicketStatuses.AnyAsync(s => !s.IsDeleted && s.Code == code)),
                Color = request.Color,
                Sequence = request.Sequence,
                IsClosed = request.IsClosed
            };

            _context.TicketStatuses.Add(status);
            await _context.SaveChangesAsync();

            return Result<TicketStatusDto>.Success(ToDto(status, 0));
        }

        public async Task<Result<TicketStatusDto>> UpdateStatusAsync(Guid id, SaveTicketStatusRequestDto request)
        {
            var status = await _context.TicketStatuses.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted);

            if (status is null)
            {
                return Result<TicketStatusDto>.NotFound("Status not found.");
            }

            var name = request.Name.Trim();

            // The ticket flow depends on which built-in statuses count as finished.
            if (TicketStatusCodes.System.Contains(status.Code) && request.IsClosed != status.IsClosed)
            {
                return Result<TicketStatusDto>.Invalid(
                    "For a built-in status you can change the name, colour and order, but not whether it counts as finished.");
            }

            if (await _context.TicketStatuses.AnyAsync(s => !s.IsDeleted && s.Id != id && s.Name == name))
            {
                return Result<TicketStatusDto>.Conflict($"A status named \"{name}\" already exists.");
            }

            status.Name = name;
            status.Color = request.Color;
            status.Sequence = request.Sequence;
            status.IsClosed = request.IsClosed;
            await _context.SaveChangesAsync();

            return Result<TicketStatusDto>.Success(
                ToDto(status, await _context.Tickets.CountAsync(t => t.StatusId == id)));
        }

        public async Task<Result> DeleteStatusAsync(Guid id)
        {
            var status = await _context.TicketStatuses.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted);

            if (status is null)
            {
                return Result.NotFound("Status not found.");
            }

            if (TicketStatusCodes.System.Contains(status.Code))
            {
                return Result.Invalid("The built-in statuses cannot be deleted.");
            }

            var tickets = await _context.Tickets.CountAsync(t => t.StatusId == id);

            if (tickets > 0)
            {
                return Result.Invalid($"{tickets} ticket(s) are in this status. Move them to another status first.");
            }

            status.IsDeleted = true;
            await _context.SaveChangesAsync();

            return Result.Success();
        }

        private static TicketStatusDto ToDto(TicketStatus status, int ticketCount) => new()
        {
            Id = status.Id,
            Name = status.Name,
            Code = status.Code,
            Color = status.Color,
            Sequence = status.Sequence,
            IsClosed = status.IsClosed,
            IsSystem = TicketStatusCodes.System.Contains(status.Code),
            TicketCount = ticketCount
        };

        // ---------- Ticket priorities ----------

        public async Task<IReadOnlyList<TicketPriorityDto>> GetPrioritiesAsync(bool forAdmin)
        {
            return await _context.TicketPriorities
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.SortOrder)
                .ThenBy(p => p.Name)
                .Select(p => new TicketPriorityDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Code = p.Code,
                    Color = p.Color,
                    SlaHours = p.SlaHours,
                    SortOrder = p.SortOrder,
                    TicketCount = forAdmin ? _context.Tickets.Count(t => t.PriorityId == p.Id) : 0
                })
                .ToListAsync();
        }

        public async Task<Result<TicketPriorityDto>> CreatePriorityAsync(SaveTicketPriorityRequestDto request)
        {
            var name = request.Name.Trim();

            if (await _context.TicketPriorities.AnyAsync(p => !p.IsDeleted && p.Name == name))
            {
                return Result<TicketPriorityDto>.Conflict($"A priority named \"{name}\" already exists.");
            }

            var priority = new TicketPriority
            {
                Id = Guid.NewGuid(),
                Name = name,
                Code = await UniqueCodeAsync(name, code => _context.TicketPriorities.AnyAsync(p => !p.IsDeleted && p.Code == code)),
                Color = request.Color,
                SlaHours = request.SlaHours,
                SortOrder = request.SortOrder
            };

            _context.TicketPriorities.Add(priority);
            await _context.SaveChangesAsync();

            return Result<TicketPriorityDto>.Success(ToDto(priority, 0));
        }

        public async Task<Result<TicketPriorityDto>> UpdatePriorityAsync(Guid id, SaveTicketPriorityRequestDto request)
        {
            var priority = await _context.TicketPriorities.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (priority is null)
            {
                return Result<TicketPriorityDto>.NotFound("Priority not found.");
            }

            var name = request.Name.Trim();

            if (await _context.TicketPriorities.AnyAsync(p => !p.IsDeleted && p.Id != id && p.Name == name))
            {
                return Result<TicketPriorityDto>.Conflict($"A priority named \"{name}\" already exists.");
            }

            // New SLA hours apply to tickets raised from now on; existing tickets keep their due date.
            priority.Name = name;
            priority.Color = request.Color;
            priority.SlaHours = request.SlaHours;
            priority.SortOrder = request.SortOrder;
            await _context.SaveChangesAsync();

            return Result<TicketPriorityDto>.Success(
                ToDto(priority, await _context.Tickets.CountAsync(t => t.PriorityId == id)));
        }

        public async Task<Result> DeletePriorityAsync(Guid id)
        {
            var priority = await _context.TicketPriorities.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (priority is null)
            {
                return Result.NotFound("Priority not found.");
            }

            if (await _context.TicketPriorities.CountAsync(p => !p.IsDeleted) == 1)
            {
                return Result.Invalid("This is the last priority. Tickets need at least one.");
            }

            priority.IsDeleted = true;
            await _context.SaveChangesAsync();

            return Result.Success();
        }

        private static TicketPriorityDto ToDto(TicketPriority priority, int ticketCount) => new()
        {
            Id = priority.Id,
            Name = priority.Name,
            Code = priority.Code,
            Color = priority.Color,
            SlaHours = priority.SlaHours,
            SortOrder = priority.SortOrder,
            TicketCount = ticketCount
        };

        // ---------- Ticket categories ----------

        public async Task<IReadOnlyList<TicketCategoryDto>> GetCategoriesAsync(bool forAdmin)
        {
            return await _context.TicketCategories
                .Where(c => !c.IsDeleted)
                .OrderBy(c => c.Name)
                .Select(c => new TicketCategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description,
                    TicketCount = forAdmin ? _context.Tickets.Count(t => t.CategoryId == c.Id) : 0
                })
                .ToListAsync();
        }

        public async Task<Result<TicketCategoryDto>> CreateCategoryAsync(SaveTicketCategoryRequestDto request)
        {
            var name = request.Name.Trim();

            if (await _context.TicketCategories.AnyAsync(c => !c.IsDeleted && c.Name == name))
            {
                return Result<TicketCategoryDto>.Conflict($"A category named \"{name}\" already exists.");
            }

            var category = new TicketCategory
            {
                Id = Guid.NewGuid(),
                Name = name,
                Description = Clean(request.Description)
            };

            _context.TicketCategories.Add(category);
            await _context.SaveChangesAsync();

            return Result<TicketCategoryDto>.Success(ToDto(category, 0));
        }

        public async Task<Result<TicketCategoryDto>> UpdateCategoryAsync(Guid id, SaveTicketCategoryRequestDto request)
        {
            var category = await _context.TicketCategories.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            if (category is null)
            {
                return Result<TicketCategoryDto>.NotFound("Category not found.");
            }

            var name = request.Name.Trim();

            if (await _context.TicketCategories.AnyAsync(c => !c.IsDeleted && c.Id != id && c.Name == name))
            {
                return Result<TicketCategoryDto>.Conflict($"A category named \"{name}\" already exists.");
            }

            category.Name = name;
            category.Description = Clean(request.Description);
            await _context.SaveChangesAsync();

            return Result<TicketCategoryDto>.Success(
                ToDto(category, await _context.Tickets.CountAsync(t => t.CategoryId == id)));
        }

        public async Task<Result> DeleteCategoryAsync(Guid id)
        {
            var category = await _context.TicketCategories.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            if (category is null)
            {
                return Result.NotFound("Category not found.");
            }

            if (await _context.TicketCategories.CountAsync(c => !c.IsDeleted) == 1)
            {
                return Result.Invalid("This is the last category. Tickets need at least one.");
            }

            category.IsDeleted = true;
            await _context.SaveChangesAsync();

            return Result.Success();
        }

        private static TicketCategoryDto ToDto(TicketCategory category, int ticketCount) => new()
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            TicketCount = ticketCount
        };

        // ---------- Helpers ----------

        private static string? Clean(string? text) =>
            string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        // Builds the fixed code for a new row from its name: "Waiting for user" -> "WAITING_FOR_USER".
        // If that code is already used, a number is added: "WAITING_FOR_USER_2".
        private static async Task<string> UniqueCodeAsync(string name, Func<string, Task<bool>> isTaken)
        {
            var baseCode = Regex.Replace(name.ToUpperInvariant(), "[^A-Z0-9]+", "_").Trim('_');

            if (baseCode.Length == 0)
            {
                baseCode = "ITEM";
            }

            if (baseCode.Length > 40)
            {
                baseCode = baseCode[..40];
            }

            var code = baseCode;

            for (var number = 2; await isTaken(code); number++)
            {
                code = $"{baseCode}_{number}";
            }

            return code;
        }
    }
}
