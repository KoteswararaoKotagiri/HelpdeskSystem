using Helpdesk.Application.Common;
using Helpdesk.Application.Features.Sla;
using Helpdesk.Application.Features.Tickets.DTOs;
using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Tickets;
using Helpdesk.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Persistence.Services
{
    // All ticket rules live here: who can see a ticket, who can assign it, how it moves between
    // statuses, and the history row written for every change. Contract: ITicketService (Application).
    public class TicketService : ITicketService
    {
        private const string TicketNotFound = "Ticket not found.";
        private const int MaxTicketNumberAttempts = 5;

        private readonly HelpdeskDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly ISlaCalculator _slaCalculator;
        private readonly IEmailNotificationService _emails;

        public TicketService(
            HelpdeskDbContext context,
            ICurrentUserService currentUser,
            ISlaCalculator slaCalculator,
            IEmailNotificationService emails)
        {
            _context = context;
            _currentUser = currentUser;
            _slaCalculator = slaCalculator;
            _emails = emails;
        }

        private bool IsAdmin => _currentUser.Role == RoleNames.Admin;

        private bool IsEngineer => _currentUser.Role == RoleNames.SupportEngineer;

        // Staff (Admin, Support Engineer) can see internal notes; everyone else cannot.
        private bool IsStaff => IsAdmin || IsEngineer;

        private IQueryable<Ticket> VisibleTickets => _context.Tickets.VisibleTo(_currentUser);

        // ---------- Create ----------

        public async Task<Result<TicketResponseDto>> CreateAsync(TicketRequestDto request)
        {
            var priority = await _context.TicketPriorities
                .FirstOrDefaultAsync(p => p.Id == request.PriorityId && !p.IsDeleted);

            if (priority is null)
            {
                return Result<TicketResponseDto>.Invalid("Priority not found.");
            }

            var category = await _context.TicketCategories
                .FirstOrDefaultAsync(c => c.Id == request.CategoryId && !c.IsDeleted);

            if (category is null)
            {
                return Result<TicketResponseDto>.Invalid("Category not found.");
            }

            var openStatus = await _context.TicketStatuses
                .FirstOrDefaultAsync(s => s.Code == TicketStatusCodes.Open);

            if (openStatus is null)
            {
                return Result<TicketResponseDto>.Invalid("Open status is not configured.");
            }

            var departmentName = await _context.Users
                .Where(u => u.Id == _currentUser.UserId)
                .Select(u => u.Department.Name)
                .FirstOrDefaultAsync();

            var now = DateTime.UtcNow;

            // The deadline is fixed now, from the priority's SLA hours, so it never moves later.
            var dueDate = _slaCalculator.Calculate(new SlaTicketContext
            {
                CreatedOn = now,
                PriorityCode = priority.Code,
                PrioritySlaHours = priority.SlaHours,
                DepartmentName = departmentName ?? string.Empty,
                CategoryName = category.Name
            }).ResolutionDueAt;

            var ticket = new Ticket
            {
                Id = Guid.NewGuid(),
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                StatusId = openStatus.Id,
                PriorityId = priority.Id,
                CategoryId = category.Id,
                CreatedByUserId = _currentUser.UserId,
                CreatedOn = now,
                DueDate = dueDate
            };

            _context.Tickets.Add(ticket);
            AddHistory(ticket.Id, TicketActions.Created, $"Ticket raised with {priority.Name} priority.");

            // The ticket number has a unique index. If two tickets are saved at the same moment
            // and pick the same number, the second save fails and we simply take the next number.
            for (var attempt = 1; ; attempt++)
            {
                ticket.TicketNumber = await NextTicketNumberAsync(now);

                try
                {
                    await _context.SaveChangesAsync();
                    break;
                }
                catch (DbUpdateException)
                {
                    var numberTaken = await _context.Tickets
                        .AnyAsync(t => t.TicketNumber == ticket.TicketNumber && t.Id != ticket.Id);

                    if (!numberTaken || attempt == MaxTicketNumberAttempts)
                    {
                        throw;
                    }
                }
            }

            await _emails.NotifyTicketCreatedAsync(ticket.Id);

            return await GetByIdAsync(ticket.Id);
        }

        // TKT-yyyyMMdd-0001, counting up within the day.
        // ponytail: sorts correctly up to 9999 tickets a day; widen the counter if that is ever reached.
        private async Task<string> NextTicketNumberAsync(DateTime now)
        {
            var prefix = $"TKT-{now:yyyyMMdd}-";

            var last = await _context.Tickets
                .Where(t => t.TicketNumber.StartsWith(prefix))
                .OrderByDescending(t => t.TicketNumber)
                .Select(t => t.TicketNumber)
                .FirstOrDefaultAsync();

            var next = last is not null && int.TryParse(last[prefix.Length..], out var lastNumber)
                ? lastNumber + 1
                : 1;

            return $"{prefix}{next:D4}";
        }

        // ---------- Read ----------

        public async Task<PagedResult<TicketResponseDto>> GetTicketsAsync(GetTicketsRequestDto request)
        {
            var query = VisibleTickets;

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = request.Search.Trim();

                query = query.Where(t =>
                    t.Title.Contains(term) ||
                    t.Description.Contains(term) ||
                    t.TicketNumber.Contains(term));
            }

            if (request.StatusId.HasValue)
            {
                query = query.Where(t => t.StatusId == request.StatusId.Value);
            }

            if (request.PriorityId.HasValue)
            {
                query = query.Where(t => t.PriorityId == request.PriorityId.Value);
            }

            if (request.AssignedToMe)
            {
                var userId = _currentUser.UserId;
                query = query.Where(t => t.AssignedToUserId == userId);
            }

            if (request.Unassigned)
            {
                query = query.Where(t => t.AssignedToUserId == null);
            }

            var totalCount = await query.CountAsync();

            var items = await Project(query
                    .OrderByDescending(t => t.CreatedOn)
                    .Skip((request.PageNumber - 1) * request.PageSize)
                    .Take(request.PageSize))
                .ToListAsync();

            items.ForEach(ApplySla);

            return new PagedResult<TicketResponseDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)request.PageSize)
            };
        }

        public async Task<Result<TicketResponseDto>> GetByIdAsync(Guid ticketId)
        {
            var ticket = await Project(VisibleTickets.Where(t => t.Id == ticketId))
                .FirstOrDefaultAsync();

            if (ticket is null)
            {
                return Result<TicketResponseDto>.NotFound(TicketNotFound);
            }

            ApplySla(ticket);
            ticket.CanAssign = CanAssign(ticket.StatusCode, ticket.AssignedToUserId);
            ticket.CanComment = ticket.StatusCode != TicketStatusCodes.Closed;
            ticket.AllowedNextStatuses = await GetAllowedNextStatusesAsync(ticket.StatusCode, ticket.AssignedToUserId);

            return Result<TicketResponseDto>.Success(ticket);
        }

        // Works out the SLA state from the due date saved on the ticket, with the same engine and
        // warning threshold (SlaSettings) as the SLA pages, so every screen agrees.
        private void ApplySla(TicketResponseDto ticket)
        {
            if (ticket.DueDate is null)
            {
                return;
            }

            var sla = _slaCalculator.Calculate(new SlaTicketContext
            {
                CreatedOn = ticket.CreatedAt,
                DueDate = ticket.DueDate,
                IsClosed = ticket.IsClosed,
                ClosedAt = ticket.IsClosed ? ticket.ResolvedOn ?? ticket.UpdatedAt : null
            });

            ticket.SlaStatus = sla.Status;
            ticket.SlaPercent = Math.Min(sla.ElapsedPercent, 100);
        }

        private IQueryable<TicketResponseDto> Project(IQueryable<Ticket> tickets)
        {
            var seesInternalNotes = IsStaff;

            return tickets.Select(t => new TicketResponseDto
            {
                Id = t.Id,
                TicketNumber = t.TicketNumber,
                Title = t.Title,
                Description = t.Description,
                StatusId = t.StatusId,
                StatusName = t.Status.Name,
                StatusCode = t.Status.Code,
                StatusColor = t.Status.Color,
                IsClosed = t.Status.IsClosed,
                PriorityId = t.PriorityId,
                PriorityName = t.Priority.Name,
                PriorityColor = t.Priority.Color,
                CategoryId = t.CategoryId,
                CategoryName = t.Category.Name,
                RequesterId = t.CreatedByUserId,
                RequesterName = t.CreatedByUser.FirstName + " " + t.CreatedByUser.LastName,
                DepartmentName = t.CreatedByUser.Department.Name,
                AssignedToUserId = t.AssignedToUserId,
                AssigneeName = t.AssignedToUser == null
                    ? null
                    : t.AssignedToUser.FirstName + " " + t.AssignedToUser.LastName,
                CommentCount = t.Comments.Count(c => seesInternalNotes || !c.IsInternal),
                AttachmentCount = t.Attachments.Count(),
                CreatedAt = t.CreatedOn,
                UpdatedAt = t.ModifiedOn,
                DueDate = t.DueDate,
                ResolvedOn = t.ResolvedOn
            });
        }

        // ---------- Assign ----------

        public async Task<Result<TicketResponseDto>> AssignAsync(Guid ticketId, Guid assignedToUserId)
        {
            var ticket = await VisibleTickets
                .Include(t => t.Status)
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket is null)
            {
                return Result<TicketResponseDto>.NotFound(TicketNotFound);
            }

            if (ticket.Status.Code is TicketStatusCodes.Resolved or TicketStatusCodes.Closed)
            {
                return Result<TicketResponseDto>.Invalid("A resolved or closed ticket cannot be assigned.");
            }

            // An Admin can assign to any engineer. An engineer can only take an unassigned ticket for themselves.
            var engineerTakingOwn = IsEngineer
                && assignedToUserId == _currentUser.UserId
                && ticket.AssignedToUserId == null;

            if (!IsAdmin && !engineerTakingOwn)
            {
                return Result<TicketResponseDto>.Forbidden("You can only take an unassigned ticket for yourself.");
            }

            if (ticket.AssignedToUserId == assignedToUserId)
            {
                return Result<TicketResponseDto>.Invalid("The ticket is already assigned to this person.");
            }

            var assigneeName = await _context.Users
                .Where(u => u.Id == assignedToUserId && u.IsActive && u.Role.Code == RoleCodes.SupportEngineer)
                .Select(u => u.FirstName + " " + u.LastName)
                .FirstOrDefaultAsync();

            if (assigneeName is null)
            {
                return Result<TicketResponseDto>.Invalid("Choose an active Support Engineer.");
            }

            var previousAssigneeName = ticket.AssignedToUserId == null
                ? null
                : await _context.Users
                    .Where(u => u.Id == ticket.AssignedToUserId)
                    .Select(u => u.FirstName + " " + u.LastName)
                    .FirstOrDefaultAsync();

            ticket.AssignedToUserId = assignedToUserId;

            if (ticket.Status.Code == TicketStatusCodes.Open)
            {
                var assignedStatus = await _context.TicketStatuses
                    .FirstOrDefaultAsync(s => s.Code == TicketStatusCodes.Assigned);

                if (assignedStatus is null)
                {
                    return Result<TicketResponseDto>.Invalid("Assigned status is not configured.");
                }

                ticket.StatusId = assignedStatus.Id;
                ticket.Status = assignedStatus;
            }

            AddHistory(
                ticket.Id,
                TicketActions.Assigned,
                previousAssigneeName is null
                    ? $"Assigned to {assigneeName}."
                    : $"Reassigned from {previousAssigneeName} to {assigneeName}.");

            await _context.SaveChangesAsync();

            await _emails.NotifyTicketAssignedAsync(ticket.Id);

            return await GetByIdAsync(ticket.Id);
        }

        private bool CanAssign(string statusCode, Guid? assignedToUserId)
        {
            if (statusCode is TicketStatusCodes.Resolved or TicketStatusCodes.Closed)
            {
                return false;
            }

            return IsAdmin || (IsEngineer && assignedToUserId == null);
        }

        // ---------- Status ----------

        public async Task<Result<TicketResponseDto>> ChangeStatusAsync(Guid ticketId, Guid statusId)
        {
            var ticket = await VisibleTickets
                .Include(t => t.Status)
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket is null)
            {
                return Result<TicketResponseDto>.NotFound(TicketNotFound);
            }

            if (!CanChangeStatus(ticket.AssignedToUserId))
            {
                return Result<TicketResponseDto>.Forbidden(
                    "Only the assigned engineer or an admin can change the status.");
            }

            var oldStatus = ticket.Status;

            var newStatus = await _context.TicketStatuses
                .FirstOrDefaultAsync(s => s.Id == statusId && !s.IsDeleted);

            if (newStatus is null)
            {
                return Result<TicketResponseDto>.Invalid("Status not found.");
            }

            if (oldStatus.Code == TicketStatusCodes.Closed)
            {
                return Result<TicketResponseDto>.Invalid("A closed ticket cannot be changed.");
            }

            if (oldStatus.Id == newStatus.Id || !CanMove(oldStatus.Code, newStatus.Code))
            {
                return Result<TicketResponseDto>.Invalid(
                    $"A ticket cannot move from {oldStatus.Name} to {newStatus.Name}.");
            }

            ticket.StatusId = newStatus.Id;
            ticket.Status = newStatus;

            // Remember when the work was finished (used for SLA), and forget it again on reopen.
            if (!oldStatus.IsClosed && newStatus.IsClosed)
            {
                ticket.ResolvedOn = DateTime.UtcNow;
            }
            else if (oldStatus.IsClosed && !newStatus.IsClosed)
            {
                ticket.ResolvedOn = null;
            }

            AddHistory(
                ticket.Id,
                TicketActions.StatusChanged,
                $"Status changed from {oldStatus.Name} to {newStatus.Name}.");

            await _context.SaveChangesAsync();

            await _emails.NotifyStatusChangedAsync(ticket.Id);

            return await GetByIdAsync(ticket.Id);
        }

        private bool CanChangeStatus(Guid? assignedToUserId) =>
            IsAdmin || (IsEngineer && assignedToUserId == _currentUser.UserId);

        // The five built-in statuses each have a fixed place in the flow. Any status an admin
        // adds (for example "Waiting for user") behaves like In Progress: a working status.
        private enum Phase { New, Assigned, Working, Resolved, Closed }

        private static Phase PhaseOf(string statusCode) => statusCode switch
        {
            TicketStatusCodes.Open => Phase.New,
            TicketStatusCodes.Assigned => Phase.Assigned,
            TicketStatusCodes.Resolved => Phase.Resolved,
            TicketStatusCodes.Closed => Phase.Closed,
            _ => Phase.Working
        };

        // Open -> Assigned happens only by assigning. After that:
        // Assigned -> working -> Resolved -> Closed, and Resolved can be reopened to a working status.
        private static bool CanMove(string fromCode, string toCode) => (PhaseOf(fromCode), PhaseOf(toCode)) switch
        {
            (Phase.Assigned, Phase.Working) => true,
            (Phase.Working, Phase.Working) => true,
            (Phase.Working, Phase.Resolved) => true,
            (Phase.Resolved, Phase.Closed) => true,
            (Phase.Resolved, Phase.Working) => true,
            _ => false
        };

        private async Task<IReadOnlyList<StatusOptionDto>> GetAllowedNextStatusesAsync(
            string currentStatusCode, Guid? assignedToUserId)
        {
            if (!CanChangeStatus(assignedToUserId))
            {
                return new List<StatusOptionDto>();
            }

            var statuses = await _context.TicketStatuses
                .Where(s => !s.IsDeleted)
                .OrderBy(s => s.Sequence)
                .Select(s => new StatusOptionDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    Code = s.Code,
                    Color = s.Color,
                    IsFinal = s.Code == TicketStatusCodes.Closed
                })
                .ToListAsync();

            return statuses
                .Where(s => s.Code != currentStatusCode && CanMove(currentStatusCode, s.Code))
                .ToList();
        }

        // ---------- Comments ----------

        public async Task<Result<TicketCommentResponseDto>> AddCommentAsync(Guid ticketId, AddCommentRequestDto request)
        {
            var statusCode = await VisibleTickets
                .Where(t => t.Id == ticketId)
                .Select(t => t.Status.Code)
                .FirstOrDefaultAsync();

            if (statusCode is null)
            {
                return Result<TicketCommentResponseDto>.NotFound(TicketNotFound);
            }

            if (statusCode == TicketStatusCodes.Closed)
            {
                return Result<TicketCommentResponseDto>.Invalid("This ticket is closed. No more comments can be added.");
            }

            if (request.IsInternal && !IsStaff)
            {
                return Result<TicketCommentResponseDto>.Forbidden("Only support staff can add internal notes.");
            }

            var comment = new TicketComment
            {
                Id = Guid.NewGuid(),
                TicketId = ticketId,
                UserId = _currentUser.UserId,
                Comment = request.Body.Trim(),
                IsInternal = request.IsInternal,
                CreatedOn = DateTime.UtcNow
            };

            _context.TicketComments.Add(comment);

            AddHistory(
                ticketId,
                request.IsInternal ? TicketActions.InternalNoteAdded : TicketActions.CommentAdded,
                comment.Comment);

            await _context.SaveChangesAsync();

            // The email goes to the requester, so internal notes are never emailed.
            if (!request.IsInternal)
            {
                await _emails.NotifyCommentAddedAsync(ticketId);
            }

            var created = await ProjectComments(_context.TicketComments.Where(c => c.Id == comment.Id))
                .FirstAsync();

            return Result<TicketCommentResponseDto>.Success(created);
        }

        public async Task<Result<IReadOnlyList<TicketCommentResponseDto>>> GetCommentsAsync(Guid ticketId)
        {
            if (!await VisibleTickets.AnyAsync(t => t.Id == ticketId))
            {
                return Result<IReadOnlyList<TicketCommentResponseDto>>.NotFound(TicketNotFound);
            }

            var seesInternalNotes = IsStaff;

            var comments = await ProjectComments(_context.TicketComments
                    .Where(c => c.TicketId == ticketId && (seesInternalNotes || !c.IsInternal))
                    .OrderBy(c => c.CreatedOn))
                .ToListAsync();

            return Result<IReadOnlyList<TicketCommentResponseDto>>.Success(comments);
        }

        private static IQueryable<TicketCommentResponseDto> ProjectComments(IQueryable<TicketComment> comments) =>
            comments.Select(c => new TicketCommentResponseDto
            {
                Id = c.Id,
                TicketId = c.TicketId,
                AuthorName = c.User.FirstName + " " + c.User.LastName,
                AuthorRole = c.User.Role.Name,
                Body = c.Comment,
                IsInternal = c.IsInternal,
                CreatedAt = c.CreatedOn
            });

        // ---------- Attachments ----------

        public async Task<Result> CanAddAttachmentAsync(Guid ticketId)
        {
            var statusCode = await VisibleTickets
                .Where(t => t.Id == ticketId)
                .Select(t => t.Status.Code)
                .FirstOrDefaultAsync();

            if (statusCode is null)
            {
                return Result.NotFound(TicketNotFound);
            }

            return statusCode == TicketStatusCodes.Closed
                ? Result.Invalid("This ticket is closed. No more files can be added.")
                : Result.Success();
        }

        public async Task<Result<TicketAttachmentResponseDto>> AddAttachmentAsync(
            Guid ticketId, string originalFileName, string storedFileName, string filePath, string contentType, long fileSize)
        {
            var allowed = await CanAddAttachmentAsync(ticketId);

            if (!allowed.IsSuccess)
            {
                return Result<TicketAttachmentResponseDto>.Failure(allowed);
            }

            var attachment = new TicketAttachment
            {
                Id = Guid.NewGuid(),
                TicketId = ticketId,
                OriginalFileName = originalFileName,
                StoredFileName = storedFileName,
                FilePath = filePath,
                ContentType = contentType,
                FileSize = fileSize,
                UploadedByUserId = _currentUser.UserId,
                CreatedOn = DateTime.UtcNow
            };

            _context.TicketAttachments.Add(attachment);
            AddHistory(ticketId, TicketActions.AttachmentUploaded, $"File \"{originalFileName}\" added.");

            await _context.SaveChangesAsync();

            var created = await ProjectAttachments(_context.TicketAttachments.Where(a => a.Id == attachment.Id))
                .FirstAsync();

            return Result<TicketAttachmentResponseDto>.Success(created);
        }

        public async Task<Result<IReadOnlyList<TicketAttachmentResponseDto>>> GetAttachmentsAsync(Guid ticketId)
        {
            if (!await VisibleTickets.AnyAsync(t => t.Id == ticketId))
            {
                return Result<IReadOnlyList<TicketAttachmentResponseDto>>.NotFound(TicketNotFound);
            }

            var attachments = await ProjectAttachments(_context.TicketAttachments
                    .Where(a => a.TicketId == ticketId)
                    .OrderByDescending(a => a.CreatedOn))
                .ToListAsync();

            return Result<IReadOnlyList<TicketAttachmentResponseDto>>.Success(attachments);
        }

        public async Task<Result<AttachmentFileDto>> GetAttachmentFileAsync(Guid ticketId, Guid attachmentId)
        {
            if (!await VisibleTickets.AnyAsync(t => t.Id == ticketId))
            {
                return Result<AttachmentFileDto>.NotFound(TicketNotFound);
            }

            var file = await _context.TicketAttachments
                .Where(a => a.Id == attachmentId && a.TicketId == ticketId)
                .Select(a => new AttachmentFileDto
                {
                    StoredFileName = a.StoredFileName,
                    FileName = a.OriginalFileName,
                    ContentType = a.ContentType
                })
                .FirstOrDefaultAsync();

            return file is null
                ? Result<AttachmentFileDto>.NotFound("File not found.")
                : Result<AttachmentFileDto>.Success(file);
        }

        private static IQueryable<TicketAttachmentResponseDto> ProjectAttachments(IQueryable<TicketAttachment> attachments) =>
            attachments.Select(a => new TicketAttachmentResponseDto
            {
                Id = a.Id,
                TicketId = a.TicketId,
                FileName = a.OriginalFileName,
                ContentType = a.ContentType,
                FileSize = a.FileSize,
                UploadedByName = a.UploadedByUser.FirstName + " " + a.UploadedByUser.LastName,
                UploadedAt = a.CreatedOn
            });

        // ---------- History ----------

        public async Task<Result<IReadOnlyList<TicketHistoryItemDto>>> GetHistoryAsync(Guid ticketId)
        {
            if (!await VisibleTickets.AnyAsync(t => t.Id == ticketId))
            {
                return Result<IReadOnlyList<TicketHistoryItemDto>>.NotFound(TicketNotFound);
            }

            var seesInternalNotes = IsStaff;

            var history = await (
                from log in _context.AuditLogs
                where log.EntityName == TicketActions.EntityName
                    && log.EntityId == ticketId
                    && (seesInternalNotes || log.Action != TicketActions.InternalNoteAdded)
                join user in _context.Users on log.PerformedByUserId equals user.Id into users
                from user in users.DefaultIfEmpty()
                orderby log.CreatedOn
                select new TicketHistoryItemDto
                {
                    Id = log.Id,
                    Action = log.Action,
                    Description = log.Changes,
                    UserName = user == null ? "System" : user.FirstName + " " + user.LastName,
                    CreatedAt = log.CreatedOn
                })
                .ToListAsync();

            return Result<IReadOnlyList<TicketHistoryItemDto>>.Success(history);
        }

        private void AddHistory(Guid ticketId, string action, string description)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityName = TicketActions.EntityName,
                EntityId = ticketId,
                Action = action,
                Changes = description,
                PerformedByUserId = _currentUser.UserId,
                CreatedOn = DateTime.UtcNow
            });
        }

        // ---------- Assignees ----------

        public async Task<IReadOnlyList<AssigneeDto>> GetAssigneesAsync()
        {
            return await _context.Users
                .Where(u => u.IsActive && u.Role.Code == RoleCodes.SupportEngineer)
                .OrderBy(u => u.FirstName)
                .ThenBy(u => u.LastName)
                .Select(u => new AssigneeDto
                {
                    Id = u.Id,
                    FullName = u.FirstName + " " + u.LastName
                })
                .ToListAsync();
        }
    }
}
