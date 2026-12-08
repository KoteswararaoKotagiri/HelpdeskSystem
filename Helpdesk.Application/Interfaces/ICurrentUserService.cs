namespace Helpdesk.Application.Interfaces
{
    public interface ICurrentUserService
    {
        // The signed-in user's id. Throws when nobody is signed in.
        Guid UserId { get; }

        // The signed-in user's id, or null when nobody is signed in.
        Guid? UserIdOrNull { get; }

        string Email { get; }

        string Role { get; }

        // True when the code runs outside a web request (background jobs, start-up).
        bool IsBackground { get; }
    }
}
