using Helpdesk.Application.Common;
using Helpdesk.Application.Features.Tickets.DTOs;

namespace Helpdesk.Application.Interfaces
{
    // Every method checks first that the signed-in user is allowed to see the ticket:
    // an Employee sees only their own tickets, a Support Engineer sees tickets assigned to
    // them plus unassigned ones, an Admin sees everything. A hidden ticket is reported as "not found".
    public interface ITicketService
    {
        Task<Result<TicketResponseDto>> CreateAsync(TicketRequestDto request);

        Task<PagedResult<TicketResponseDto>> GetTicketsAsync(GetTicketsRequestDto request);

        Task<Result<TicketResponseDto>> GetByIdAsync(Guid ticketId);

        Task<Result<TicketResponseDto>> AssignAsync(Guid ticketId, Guid assignedToUserId);

        Task<Result<TicketResponseDto>> ChangeStatusAsync(Guid ticketId, Guid statusId);

        Task<Result<TicketCommentResponseDto>> AddCommentAsync(Guid ticketId, AddCommentRequestDto request);

        Task<Result<IReadOnlyList<TicketCommentResponseDto>>> GetCommentsAsync(Guid ticketId);

        // Call before saving an upload to disk, so no file is written for a ticket the user cannot change.
        Task<Result> CanAddAttachmentAsync(Guid ticketId);

        Task<Result<TicketAttachmentResponseDto>> AddAttachmentAsync(
            Guid ticketId, string originalFileName, string storedFileName, string filePath, string contentType, long fileSize);

        Task<Result<IReadOnlyList<TicketAttachmentResponseDto>>> GetAttachmentsAsync(Guid ticketId);

        Task<Result<AttachmentFileDto>> GetAttachmentFileAsync(Guid ticketId, Guid attachmentId);

        Task<Result<IReadOnlyList<TicketHistoryItemDto>>> GetHistoryAsync(Guid ticketId);

        // Active Support Engineers a ticket can be assigned to.
        Task<IReadOnlyList<AssigneeDto>> GetAssigneesAsync();
    }
}
