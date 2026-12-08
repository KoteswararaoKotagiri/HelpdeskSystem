using Helpdesk.Domain.Entities.Identity;

namespace Helpdesk.Application.Interfaces
{
    public interface IJwtService
    {
        (string Token, DateTime ExpiresAt) GenerateToken(User user, string role);
    }
}
