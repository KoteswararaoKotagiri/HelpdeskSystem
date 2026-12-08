using Helpdesk.Application.Features.Auth.DTOs;
using Helpdesk.Application.Interfaces;
using Helpdesk.Domain.Common;
using Helpdesk.Domain.Entities.Identity;
using Helpdesk.Infrastructure.Authentication;
using Helpdesk.Persistence.Contexts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.API.Controllers
{

    [ApiController]
    [Route("api/[controller]")]
    [EnableRateLimiting("auth")]
    public class AuthController : ApiControllerBase
    {
        private readonly HelpdeskDbContext _context;
        private readonly IJwtService _jwtService;

        public AuthController(
            HelpdeskDbContext context,
            IJwtService jwtService)
        {
            _context = context;
            _jwtService = jwtService;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterRequestDto request)
        {
            var email = request.Email.Trim().ToLowerInvariant();

            var exists = await _context.Users
                .AnyAsync(x => x.Email == email);

            if (exists)
            {
                return Error(StatusCodes.Status409Conflict, "This email is already registered.");
            }

            // Self sign-up always creates an Employee. Only an admin can give someone a higher role.
            var employeeRole = await _context.Roles
                .FirstOrDefaultAsync(x => x.Code == RoleCodes.Employee);

            if (employeeRole == null)
            {
                return Error(StatusCodes.Status500InternalServerError, "The Employee role is not set up.");
            }

            var departmentExists = await _context.Departments
                .AnyAsync(x => x.Id == request.DepartmentId && x.IsActive && !x.IsDeleted);

            if (!departmentExists)
            {
                return Error(StatusCodes.Status400BadRequest, "Department not found.");
            }

            var user = new User
            {
                Id = Guid.NewGuid(),
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = email,
                PasswordHash = PasswordHasher.Hash(request.Password),
                RoleId = employeeRole.Id,
                DepartmentId = request.DepartmentId,
                IsActive = true,
                CreatedOn = DateTime.UtcNow
            };

            _context.Users.Add(user);

            await _context.SaveChangesAsync();

            return Ok(new { message = "User registered successfully." });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequestDto request)
        {
            var email = request.Email.Trim().ToLowerInvariant();

            var user = await _context.Users
                .Include(x => x.Role)
                .FirstOrDefaultAsync(x => x.Email == email);

            if (user == null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            {
                return Error(StatusCodes.Status401Unauthorized, "Invalid email or password.");
            }

            // Checked only after the password, so nobody can use this to find out which accounts exist.
            if (!user.IsActive)
            {
                return Error(
                    StatusCodes.Status403Forbidden,
                    "Your account has been deactivated. Please contact an administrator.");
            }

            // Set directly in the database so signing in does not count as an edit of the user record.
            var now = DateTime.UtcNow;
            await _context.Users
                .Where(x => x.Id == user.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.LastLoginAt, now));

            var (token, expiresAt) = _jwtService.GenerateToken(
                user,
                user.Role.Name);

            var response = new LoginResponseDto
            {
                Token = token,
                ExpiresAt = expiresAt,
                UserId = user.Id,
                Email = user.Email,
                FullName = $"{user.FirstName} {user.LastName}",
                Role = user.Role.Name
            };

            return Ok(response);
        }
    }
}
