using Helpdesk.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.API.Controllers
{
    // Shared by every controller so all errors leave the API in one format:
    // RFC 7807 problem details, e.g. { "title": "Not Found", "status": 404, "detail": "Ticket not found." }.
    // The Angular app shows "detail" to the user (api/api-error.ts).
    public abstract class ApiControllerBase : ControllerBase
    {
        protected IActionResult ToResponse<T>(Result<T> result)
        {
            return result.IsSuccess ? Ok(result.Data) : ToResponse((Result)result);
        }

        protected IActionResult ToResponse(Result result)
        {
            return result.Status switch
            {
                ResultStatus.Success => Ok(),
                ResultStatus.NotFound => Error(StatusCodes.Status404NotFound, result.Error),
                ResultStatus.Conflict => Error(StatusCodes.Status409Conflict, result.Error),
                ResultStatus.Forbidden => Error(StatusCodes.Status403Forbidden, result.Error),
                _ => Error(StatusCodes.Status400BadRequest, result.Error)
            };
        }

        protected IActionResult Error(int statusCode, string? message)
        {
            return Problem(detail: message, statusCode: statusCode);
        }
    }
}
