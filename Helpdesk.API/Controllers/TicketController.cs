using Helpdesk.Application.Configuration;
using Helpdesk.Application.Features.Tickets.DTOs;
using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Helpdesk.Infrastructure.Notifications;
using Helpdesk.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Helpdesk.API.Controllers
{

    // Thin HTTP layer. The ticket rules (who can see, assign and move a ticket) are in TicketService.
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class TicketController : ApiControllerBase
    {
        private readonly ITicketService _tickets;
        private readonly ICurrentUserService _currentUser;
        private readonly IFileStorageService _fileStorageService;
        private readonly INotificationService _notificationService;

        // Size limit and allowed file types come from appsettings.json ("Uploads").
        private readonly UploadSettings _uploads;

        public TicketController(
            ITicketService tickets,
            ICurrentUserService currentUser,
            IFileStorageService fileStorageService,
            INotificationService notificationService,
            IOptions<UploadSettings> uploads)
        {
            _tickets = tickets;
            _currentUser = currentUser;
            _fileStorageService = fileStorageService;
            _notificationService = notificationService;
            _uploads = uploads.Value;
        }

        [HttpPost]
        public async Task<IActionResult> CreateTicket(TicketRequestDto request)
        {
            var result = await _tickets.CreateAsync(request);

            return result.IsSuccess
                ? CreatedAtAction(nameof(GetTicket), new { ticketId = result.Data!.Id }, result.Data)
                : ToResponse(result);
        }

        [HttpGet]
        public async Task<IActionResult> GetTickets([FromQuery] GetTicketsRequestDto request)
        {
            return Ok(await _tickets.GetTicketsAsync(request));
        }

        [HttpGet("{ticketId:guid}")]
        public async Task<IActionResult> GetTicket(Guid ticketId)
        {
            return ToResponse(await _tickets.GetByIdAsync(ticketId));
        }

        // Support Engineers a ticket can be assigned to.
        [HttpGet("assignees")]
        [Authorize(Roles = RoleNames.Staff)]
        public async Task<IActionResult> GetAssignees()
        {
            return Ok(await _tickets.GetAssigneesAsync());
        }

        [HttpPut("{ticketId:guid}/assign")]
        [Authorize(Roles = RoleNames.Staff)]
        public async Task<IActionResult> AssignTicket(Guid ticketId, AssignTicketRequestDto request)
        {
            var result = await _tickets.AssignAsync(ticketId, request.AssignedToUserId);

            if (result.IsSuccess)
            {
                var ticket = result.Data!;

                if (ticket.AssignedToUserId is { } assigneeId && assigneeId != _currentUser.UserId)
                {
                    await _notificationService.SendTicketAssigned(
                        assigneeId,
                        Payload(ticket, $"Ticket {ticket.TicketNumber} was assigned to you."));
                }

                if (ticket.RequesterId != _currentUser.UserId)
                {
                    await _notificationService.SendTicketUpdated(
                        ticket.RequesterId,
                        Payload(ticket, $"Ticket {ticket.TicketNumber} was assigned to {ticket.AssigneeName}."));
                }
            }

            return ToResponse(result);
        }

        [HttpPut("{ticketId:guid}/status")]
        [Authorize(Roles = RoleNames.Staff)]
        public async Task<IActionResult> UpdateStatus(Guid ticketId, UpdateTicketStatusRequestDto request)
        {
            var result = await _tickets.ChangeStatusAsync(ticketId, request.StatusId);

            if (result.IsSuccess)
            {
                var ticket = result.Data!;
                var payload = Payload(ticket, $"Ticket {ticket.TicketNumber} is now {ticket.StatusName}.");

                foreach (var userId in OthersOn(ticket, includeRequester: true))
                {
                    await _notificationService.SendTicketUpdated(userId, payload);
                }
            }

            return ToResponse(result);
        }

        [HttpPost("{ticketId:guid}/comments")]
        public async Task<IActionResult> AddComment(Guid ticketId, AddCommentRequestDto request)
        {
            var result = await _tickets.AddCommentAsync(ticketId, request);

            if (result.IsSuccess)
            {
                var ticket = (await _tickets.GetByIdAsync(ticketId)).Data;

                if (ticket != null)
                {
                    var payload = Payload(ticket, $"New comment on ticket {ticket.TicketNumber}.");

                    // An internal note must never reach the requester.
                    foreach (var userId in OthersOn(ticket, includeRequester: !request.IsInternal))
                    {
                        await _notificationService.SendCommentAdded(userId, payload);
                    }
                }
            }

            return ToResponse(result);
        }

        [HttpGet("{ticketId:guid}/comments")]
        public async Task<IActionResult> GetComments(Guid ticketId)
        {
            return ToResponse(await _tickets.GetCommentsAsync(ticketId));
        }

        [HttpPost("{ticketId:guid}/attachments")]
        public async Task<IActionResult> UploadAttachment(Guid ticketId, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return Error(StatusCodes.Status400BadRequest, "Please choose a file.");
            }

            if (file.Length > _uploads.MaxFileSizeBytes)
            {
                return Error(
                    StatusCodes.Status400BadRequest,
                    $"The file is larger than {_uploads.MaxFileSizeMb} MB.");
            }

            // The content type the browser claims is ignored; the type comes from the allowed list.
            var extension = Path.GetExtension(file.FileName);

            if (!_uploads.AllowedTypes.TryGetValue(extension, out var contentType))
            {
                return Error(
                    StatusCodes.Status400BadRequest,
                    $"This file type is not allowed. Allowed types: {string.Join(", ", _uploads.AllowedTypes.Keys)}.");
            }

            // Check access before anything is written to disk.
            var allowed = await _tickets.CanAddAttachmentAsync(ticketId);

            if (!allowed.IsSuccess)
            {
                return ToResponse(allowed);
            }

            var stored = await _fileStorageService.SaveFileAsync(file);

            return ToResponse(await _tickets.AddAttachmentAsync(
                ticketId,
                Path.GetFileName(file.FileName),
                stored.StoredFileName,
                stored.FilePath,
                contentType,
                file.Length));
        }

        [HttpGet("{ticketId:guid}/attachments")]
        public async Task<IActionResult> GetAttachments(Guid ticketId)
        {
            return ToResponse(await _tickets.GetAttachmentsAsync(ticketId));
        }

        // The only way to read an uploaded file. Uploads are stored outside wwwroot.
        [HttpGet("{ticketId:guid}/attachments/{attachmentId:guid}/download")]
        public async Task<IActionResult> DownloadAttachment(Guid ticketId, Guid attachmentId)
        {
            var result = await _tickets.GetAttachmentFileAsync(ticketId, attachmentId);

            if (!result.IsSuccess)
            {
                return ToResponse(result);
            }

            var fullPath = _fileStorageService.GetPhysicalPath(result.Data!.StoredFileName);

            if (fullPath == null)
            {
                return Error(StatusCodes.Status404NotFound, "The file is no longer on the server.");
            }

            return PhysicalFile(fullPath, result.Data.ContentType, result.Data.FileName);
        }

        [HttpGet("{ticketId:guid}/history")]
        public async Task<IActionResult> GetHistory(Guid ticketId)
        {
            return ToResponse(await _tickets.GetHistoryAsync(ticketId));
        }

        private static object Payload(TicketResponseDto ticket, string message) => new
        {
            TicketId = ticket.Id,
            ticket.TicketNumber,
            Message = message
        };

        // The requester and the assignee, minus whoever made the change (they already know).
        private IEnumerable<Guid> OthersOn(TicketResponseDto ticket, bool includeRequester)
        {
            var me = _currentUser.UserId;
            var people = new List<Guid>();

            if (includeRequester)
            {
                people.Add(ticket.RequesterId);
            }

            if (ticket.AssignedToUserId is { } assigneeId)
            {
                people.Add(assigneeId);
            }

            return people.Where(id => id != me).Distinct();
        }
    }
}
