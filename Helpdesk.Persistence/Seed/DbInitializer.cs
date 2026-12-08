using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Identity;
using Helpdesk.Domain.Entities.Masters;
using Helpdesk.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Helpdesk.Persistence.Seed
{

    // Starting data for a new database. Each list is filled only when it is empty, so running it
    // again changes nothing. After the first run everything here can be edited on the admin screens.
    // (Scripts/helpdesk_seed.sql inserts the same rows for databases that are set up by script.)
    public static class DbInitializer
    {
        public static async Task SeedAsync(HelpdeskDbContext context)
        {
            if (!context.Roles.Any())
            {
                context.Roles.AddRange(
                    new Role
                    {
                        Id = Guid.NewGuid(),
                        Name = RoleNames.Admin,
                        Code = RoleCodes.Admin,
                        IsActive = true,
                        CreatedOn = DateTime.UtcNow
                    },
                    new Role
                    {
                        Id = Guid.NewGuid(),
                        Name = RoleNames.SupportEngineer,
                        Code = RoleCodes.SupportEngineer,
                        IsActive = true,
                        CreatedOn = DateTime.UtcNow
                    },
                    new Role
                    {
                        Id = Guid.NewGuid(),
                        Name = RoleNames.Employee,
                        Code = RoleCodes.Employee,
                        IsActive = true,
                        CreatedOn = DateTime.UtcNow
                    }
                );
            }

            if (!context.TicketStatuses.Any())
            {
                context.TicketStatuses.AddRange(
                    new TicketStatus
                    {
                        Id = Guid.NewGuid(),
                        Name = "Open",
                        Code = TicketStatusCodes.Open,
                        Color = "#ff9800",
                        Sequence = 1,
                        IsClosed = false,
                        CreatedOn = DateTime.UtcNow
                    },
                    new TicketStatus
                    {
                        Id = Guid.NewGuid(),
                        Name = "Assigned",
                        Code = TicketStatusCodes.Assigned,
                        Color = "#9c27b0",
                        Sequence = 2,
                        IsClosed = false,
                        CreatedOn = DateTime.UtcNow
                    },
                    new TicketStatus
                    {
                        Id = Guid.NewGuid(),
                        Name = "In Progress",
                        Code = TicketStatusCodes.InProgress,
                        Color = "#2196f3",
                        Sequence = 3,
                        IsClosed = false,
                        CreatedOn = DateTime.UtcNow
                    },
                    new TicketStatus
                    {
                        Id = Guid.NewGuid(),
                        Name = "Resolved",
                        Code = TicketStatusCodes.Resolved,
                        Color = "#4caf50",
                        Sequence = 4,
                        IsClosed = true,
                        CreatedOn = DateTime.UtcNow
                    },
                    new TicketStatus
                    {
                        Id = Guid.NewGuid(),
                        Name = "Closed",
                        Code = TicketStatusCodes.Closed,
                        Color = "#607d8b",
                        Sequence = 5,
                        IsClosed = true,
                        CreatedOn = DateTime.UtcNow
                    }
                );
            }

            if (!context.TicketPriorities.Any())
            {
                context.TicketPriorities.AddRange(
                    new TicketPriority
                    {
                        Id = Guid.NewGuid(),
                        Name = "Low",
                        Code = TicketPriorityCodes.Low,
                        Color = "#3b6d11",
                        SlaHours = 48,
                        SortOrder = 1,
                        CreatedOn = DateTime.UtcNow
                    },
                    new TicketPriority
                    {
                        Id = Guid.NewGuid(),
                        Name = "Medium",
                        Code = TicketPriorityCodes.Medium,
                        Color = "#185fa5",
                        SlaHours = 24,
                        SortOrder = 2,
                        CreatedOn = DateTime.UtcNow
                    },
                    new TicketPriority
                    {
                        Id = Guid.NewGuid(),
                        Name = "High",
                        Code = TicketPriorityCodes.High,
                        Color = "#ba7517",
                        SlaHours = 8,
                        SortOrder = 3,
                        CreatedOn = DateTime.UtcNow
                    },
                    new TicketPriority
                    {
                        Id = Guid.NewGuid(),
                        Name = "Critical",
                        Code = TicketPriorityCodes.Critical,
                        Color = "#d94141",
                        SlaHours = 4,
                        SortOrder = 4,
                        CreatedOn = DateTime.UtcNow
                    }
                );
            }
            #region Departments

            if (!context.Departments.Any())
            {
                context.Departments.AddRange(
                    new Department
                    {
                        Id = Guid.NewGuid(),
                        Name = "IT Support",
                        Description = "Handles technical issues",
                        IsActive = true,
                        CreatedOn = DateTime.UtcNow
                    },

                    new Department
                    {
                        Id = Guid.NewGuid(),
                        Name = "Human Resources",
                        Description = "Handles HR operations",
                        IsActive = true,
                        CreatedOn = DateTime.UtcNow
                    },

                    new Department
                    {
                        Id = Guid.NewGuid(),
                        Name = "Finance",
                        Description = "Handles finance operations",
                        IsActive = true,
                        CreatedOn = DateTime.UtcNow
                    }
                );
            }

            #endregion
            #region Ticket Categories

            if (!context.TicketCategories.Any())
            {
                context.TicketCategories.AddRange(
                    new TicketCategory
                    {
                        Id = Guid.NewGuid(),
                        Name = "Software",
                        Description = "Software related issues",
                        CreatedOn = DateTime.UtcNow
                    },

                    new TicketCategory
                    {
                        Id = Guid.NewGuid(),
                        Name = "Hardware",
                        Description = "Hardware related issues",
                        CreatedOn = DateTime.UtcNow
                    },

                    new TicketCategory
                    {
                        Id = Guid.NewGuid(),
                        Name = "Network",
                        Description = "Network related issues",
                        CreatedOn = DateTime.UtcNow
                    }
                );
            }

            #endregion
            await context.SaveChangesAsync();
        }

        // Creates the first admin, only when the database has no users at all.
        // Called in Development only. The email and password come from configuration
        // (SeedAdmin:Email, and SeedAdmin:Password kept in user-secrets), never from code.
        public static async Task SeedAdminAsync(
            HelpdeskDbContext context,
            string? email,
            string? password,
            ILogger logger)
        {
            if (await context.Users.AnyAsync())
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning(
                    "The database has no users and SeedAdmin:Email / SeedAdmin:Password are not set, " +
                    "so no admin was created. Set them and restart: " +
                    "dotnet user-secrets set \"SeedAdmin:Password\" \"<password>\" --project Helpdesk.API");
                return;
            }

            var adminRole = await context.Roles
                .FirstAsync(r => r.Code == RoleCodes.Admin);

            var department = await context.Departments
                .OrderBy(d => d.Name)
                .FirstAsync();

            context.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                FirstName = "System",
                LastName = "Administrator",
                Email = email.Trim().ToLowerInvariant(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                RoleId = adminRole.Id,
                DepartmentId = department.Id,
                IsActive = true,
                CreatedOn = DateTime.UtcNow
            });

            await context.SaveChangesAsync();

            logger.LogInformation("Created the first admin user {Email}.", email);
        }
    }
}
