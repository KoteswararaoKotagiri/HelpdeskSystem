using Helpdesk.Application.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace Helpdesk.Infrastructure.Authentication
{
    public class CurrentUserService : ICurrentUserService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUserService(
            IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public Guid UserId =>
            UserIdOrNull
            ?? throw new Exception("User Id not found");

        public Guid? UserIdOrNull =>
            Guid.TryParse(
                _httpContextAccessor.HttpContext?
                    .User?
                    .FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId)
                ? userId
                : null;

        public string Email =>
            _httpContextAccessor.HttpContext?
                .User?
                .FindFirstValue(ClaimTypes.Email)
            ?? string.Empty;

        public string Role =>
            _httpContextAccessor.HttpContext?
                .User?
                .FindFirstValue(ClaimTypes.Role)
            ?? string.Empty;

        public bool IsBackground =>
            _httpContextAccessor.HttpContext is null;
    }
}
