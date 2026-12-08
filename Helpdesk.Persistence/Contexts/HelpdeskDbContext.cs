using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Identity;
using Helpdesk.Domain.Entities.Masters;
using Helpdesk.Domain.Entities.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Persistence.Contexts
{
    public class HelpdeskDbContext : DbContext
    {
        private readonly ICurrentUserService? _currentUser;

        // currentUser is optional so the context also works at design time (dotnet ef) and in tests.
        public HelpdeskDbContext(
            DbContextOptions<HelpdeskDbContext> options,
            ICurrentUserService? currentUser = null)
            : base(options)
        {
            _currentUser = currentUser;
        }

        public DbSet<User> Users => Set<User>();

        public DbSet<Role> Roles => Set<Role>();

        public DbSet<Department> Departments => Set<Department>();

        public DbSet<Ticket> Tickets => Set<Ticket>();

        public DbSet<TicketStatus> TicketStatuses => Set<TicketStatus>();

        public DbSet<TicketPriority> TicketPriorities => Set<TicketPriority>();

        public DbSet<TicketCategory> TicketCategories => Set<TicketCategory>();

        public DbSet<TicketComment> TicketComments => Set<TicketComment>();

        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();

        // Rule for every relationship: deleting a row never silently deletes other rows (Restrict).
        // The one exception is a ticket's own comments and files, which go with the ticket (Cascade).
        // Master rows are never really deleted anyway: the admin screens only mark them IsDeleted.
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // A code is unique among the rows that are not deleted, so a deleted name can be used again.
            const string NotDeleted = "[IsDeleted] = 0";

            modelBuilder.Entity<User>(user =>
            {
                user.Property(u => u.FirstName).HasMaxLength(100);
                user.Property(u => u.LastName).HasMaxLength(100);
                user.Property(u => u.Email).HasMaxLength(256);
                user.Property(u => u.PasswordHash).HasMaxLength(200);
                user.HasIndex(u => u.Email).IsUnique();

                user.HasOne(u => u.Role).WithMany().HasForeignKey(u => u.RoleId).OnDelete(DeleteBehavior.Restrict);
                user.HasOne(u => u.Department).WithMany().HasForeignKey(u => u.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Role>(role =>
            {
                role.Property(r => r.Name).HasMaxLength(100);
                role.Property(r => r.Code).HasMaxLength(50);
                role.HasIndex(r => r.Code).IsUnique().HasFilter(NotDeleted);
            });

            modelBuilder.Entity<Department>(department =>
            {
                department.Property(d => d.Name).HasMaxLength(100);
                department.Property(d => d.Description).HasMaxLength(500);
            });

            modelBuilder.Entity<TicketStatus>(status =>
            {
                status.Property(s => s.Name).HasMaxLength(100);
                status.Property(s => s.Code).HasMaxLength(50);
                status.Property(s => s.Color).HasMaxLength(20);
                status.HasIndex(s => s.Code).IsUnique().HasFilter(NotDeleted);
            });

            modelBuilder.Entity<TicketPriority>(priority =>
            {
                priority.Property(p => p.Name).HasMaxLength(100);
                priority.Property(p => p.Code).HasMaxLength(50);
                priority.Property(p => p.Color).HasMaxLength(20);
                priority.HasIndex(p => p.Code).IsUnique().HasFilter(NotDeleted);
            });

            modelBuilder.Entity<TicketCategory>(category =>
            {
                category.Property(c => c.Name).HasMaxLength(100);
                category.Property(c => c.Description).HasMaxLength(500);
            });

            modelBuilder.Entity<Ticket>(ticket =>
            {
                ticket.Property(t => t.TicketNumber).HasMaxLength(40);
                ticket.Property(t => t.Title).HasMaxLength(200);
                ticket.Property(t => t.Description).HasMaxLength(4000);
                ticket.HasIndex(t => t.TicketNumber).IsUnique();
                ticket.HasIndex(t => t.CreatedOn);

                ticket.HasOne(t => t.Status).WithMany().HasForeignKey(t => t.StatusId).OnDelete(DeleteBehavior.Restrict);
                ticket.HasOne(t => t.Priority).WithMany().HasForeignKey(t => t.PriorityId).OnDelete(DeleteBehavior.Restrict);
                ticket.HasOne(t => t.Category).WithMany().HasForeignKey(t => t.CategoryId).OnDelete(DeleteBehavior.Restrict);

                ticket.HasOne(t => t.CreatedByUser)
                    .WithMany()
                    .HasForeignKey(t => t.CreatedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                ticket.HasOne(t => t.AssignedToUser)
                    .WithMany()
                    .HasForeignKey(t => t.AssignedToUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TicketComment>(comment =>
            {
                comment.Property(c => c.Comment).HasMaxLength(4000);

                comment.HasOne(c => c.Ticket).WithMany(t => t.Comments).HasForeignKey(c => c.TicketId).OnDelete(DeleteBehavior.Cascade);
                comment.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TicketAttachment>(attachment =>
            {
                attachment.Property(a => a.OriginalFileName).HasMaxLength(260);
                attachment.Property(a => a.StoredFileName).HasMaxLength(100);
                attachment.Property(a => a.FilePath).HasMaxLength(400);
                attachment.Property(a => a.ContentType).HasMaxLength(150);

                attachment.HasOne(a => a.Ticket).WithMany(t => t.Attachments).HasForeignKey(a => a.TicketId).OnDelete(DeleteBehavior.Cascade);
                attachment.HasOne(a => a.UploadedByUser).WithMany().HasForeignKey(a => a.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AuditLog>(log =>
            {
                log.Property(l => l.EntityName).HasMaxLength(100);
                log.Property(l => l.Action).HasMaxLength(100);
                log.Property(l => l.Changes).HasMaxLength(4000);

                // A ticket's history is read by (EntityName, EntityId).
                log.HasIndex(l => new { l.EntityName, l.EntityId });

                log.HasOne<User>().WithMany().HasForeignKey(l => l.PerformedByUserId).OnDelete(DeleteBehavior.Restrict);
            });
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            StampAuditFields();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            StampAuditFields();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        // Fills CreatedOn/CreatedBy on new rows and ModifiedOn/ModifiedBy on changed rows,
        // so no caller has to remember to. The user is null for background jobs and start-up.
        private void StampAuditFields()
        {
            var now = DateTime.UtcNow;
            var userId = _currentUser?.UserIdOrNull;

            foreach (var entry in ChangeTracker.Entries<BaseEntity>())
            {
                if (entry.State == EntityState.Added)
                {
                    if (entry.Entity.CreatedOn == default)
                    {
                        entry.Entity.CreatedOn = now;
                    }

                    entry.Entity.CreatedBy ??= userId;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.ModifiedOn = now;
                    entry.Entity.ModifiedBy = userId;
                }
            }
        }
    }
}
