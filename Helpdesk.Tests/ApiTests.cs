using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Helpdesk.Domain.Common;

namespace Helpdesk.Tests;

// The key things, run against the real API in memory: sign-in, roles and the main ticket flow.
public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Test-Pass1";

    private readonly HttpClient _api = factory.CreateClient();

    [Fact]
    public async Task Admin_signs_in_and_a_wrong_password_is_refused()
    {
        var admin = await SignIn(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        Assert.Equal(RoleNames.Admin, admin.Role);
        Assert.NotEmpty(admin.Token);

        var wrong = await Send(HttpMethod.Post, "/api/auth/login", body: new { email = ApiFactory.AdminEmail, password = "Wrong-Pass1" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Status);
    }

    [Fact]
    public async Task Sign_up_cannot_choose_the_Admin_role()
    {
        var adminRoleId = await IdByCode("/api/master/roles", await AdminToken(), RoleCodes.Admin);
        var email = NewEmail();

        var signUp = await Send(HttpMethod.Post, "/api/auth/register", body: new
        {
            firstName = "Asha",
            lastName = "Sneaky",
            email,
            password = Password,
            departmentId = await FirstId("/api/master/departments"),
            roleId = adminRoleId
        });

        Assert.True(signUp.Ok, signUp.Text);

        var user = await SignIn(email, Password);

        Assert.Equal(RoleNames.Employee, user.Role);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/users", user.Token)).Status);
    }

    [Fact]
    public async Task Deactivated_user_is_blocked()
    {
        var user = await NewEmployee();

        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/api/ticket", user.Token)).Status);

        var deactivate = await Send(HttpMethod.Delete, $"/api/users/{user.UserId}", await AdminToken());

        Assert.True(deactivate.Ok, deactivate.Text);

        // The token they already hold stops working, and they cannot sign in again.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/ticket", user.Token)).Status);

        var signIn = await Send(HttpMethod.Post, "/api/auth/login", body: new { email = user.Email, password = Password });

        Assert.Equal(HttpStatusCode.Forbidden, signIn.Status);
    }

    [Fact]
    public async Task Each_role_reaches_only_what_it_may()
    {
        var employee = await NewEmployee();

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/ticket")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/users", employee.Token)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/api/master/ticket-categories", employee.Token, new { name = "Not allowed" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/api/users", await AdminToken())).Status);
    }

    [Fact]
    public async Task Ticket_goes_from_created_to_closed()
    {
        var adminToken = await AdminToken();
        var employee = await NewEmployee();

        // The admin adds a Support Engineer.
        var engineerEmail = NewEmail();
        var added = await Send(HttpMethod.Post, "/api/users", adminToken, new
        {
            firstName = "Esha",
            lastName = "Engineer",
            email = engineerEmail,
            password = Password,
            roleId = await IdByCode("/api/master/roles", adminToken, RoleCodes.SupportEngineer),
            departmentId = await FirstId("/api/master/departments")
        });

        Assert.True(added.Ok, added.Text);

        var engineer = await SignIn(engineerEmail, Password);

        // The employee raises a ticket.
        var created = await Send(HttpMethod.Post, "/api/ticket", employee.Token, new
        {
            title = "Laptop will not start",
            description = "Black screen after the update.",
            priorityId = await FirstId("/api/master/ticket-priorities", employee.Token),
            categoryId = await FirstId("/api/master/ticket-categories", employee.Token)
        });

        Assert.True(created.Ok, created.Text);
        Assert.Equal(TicketStatusCodes.Open, created.Body.GetProperty("statusCode").GetString());

        var ticket = $"/api/ticket/{created.Body.GetProperty("id").GetGuid()}";
        var assignment = new { assignedToUserId = engineer.UserId };

        // Only the admin can assign it.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"{ticket}/assign", employee.Token, assignment)).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"{ticket}/assign", adminToken, assignment)).Status);
        Assert.Equal(TicketStatusCodes.Assigned, await StatusOf(ticket, employee.Token));

        // The engineer cannot skip a step, and the employee cannot move it at all.
        Assert.False((await Move(ticket, engineer.Token, TicketStatusCodes.Resolved)).Ok);
        Assert.Equal(HttpStatusCode.Forbidden, (await Move(ticket, employee.Token, TicketStatusCodes.InProgress)).Status);

        foreach (var code in new[] { TicketStatusCodes.InProgress, TicketStatusCodes.Resolved, TicketStatusCodes.Closed })
        {
            var moved = await Move(ticket, engineer.Token, code);

            Assert.True(moved.Ok, moved.Text);
            Assert.Equal(code, await StatusOf(ticket, employee.Token));
        }

        // The employee sees every step in the history.
        var history = await Send(HttpMethod.Get, $"{ticket}/history", employee.Token);
        var actions = history.Body.EnumerateArray().Select(step => step.GetProperty("action").GetString() ?? "").ToArray();
        var expected = new[] { TicketActions.Created, TicketActions.Assigned, TicketActions.StatusChanged, TicketActions.StatusChanged, TicketActions.StatusChanged };

        Assert.Equal(expected, actions);
    }

    private sealed record Reply(HttpStatusCode Status, JsonElement Body, string Text)
    {
        public bool Ok => (int)Status is >= 200 and < 300;
    }

    private sealed record SignedIn(string Email, string Token, Guid UserId, string Role);

    private async Task<Reply> Send(HttpMethod method, string path, string? token = null, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await _api.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var isJson = text.StartsWith('{') || text.StartsWith('[');

        return new Reply(response.StatusCode, isJson ? JsonDocument.Parse(text).RootElement.Clone() : default, text);
    }

    private async Task<SignedIn> SignIn(string email, string password)
    {
        var reply = await Send(HttpMethod.Post, "/api/auth/login", body: new { email, password });

        Assert.True(reply.Ok, reply.Text);

        return new SignedIn(
            email,
            reply.Body.GetProperty("token").GetString()!,
            reply.Body.GetProperty("userId").GetGuid(),
            reply.Body.GetProperty("role").GetString()!);
    }

    private async Task<string> AdminToken() => (await SignIn(ApiFactory.AdminEmail, ApiFactory.AdminPassword)).Token;

    private static string NewEmail() => $"user.{Guid.NewGuid():N}@test.local";

    // Signs up through the public sign-up API, like a real new user.
    private async Task<SignedIn> NewEmployee()
    {
        var email = NewEmail();
        var signUp = await Send(HttpMethod.Post, "/api/auth/register", body: new
        {
            firstName = "Asha",
            lastName = "Employee",
            email,
            password = Password,
            departmentId = await FirstId("/api/master/departments")
        });

        Assert.True(signUp.Ok, signUp.Text);

        return await SignIn(email, Password);
    }

    private async Task<Guid> FirstId(string listPath, string? token = null) =>
        (await Send(HttpMethod.Get, listPath, token)).Body.EnumerateArray().First().GetProperty("id").GetGuid();

    private async Task<Guid> IdByCode(string listPath, string token, string code) =>
        (await Send(HttpMethod.Get, listPath, token)).Body.EnumerateArray()
            .First(item => item.GetProperty("code").GetString() == code)
            .GetProperty("id").GetGuid();

    private async Task<string?> StatusOf(string ticketPath, string token) =>
        (await Send(HttpMethod.Get, ticketPath, token)).Body.GetProperty("statusCode").GetString();

    private async Task<Reply> Move(string ticketPath, string token, string statusCode) =>
        await Send(HttpMethod.Put, $"{ticketPath}/status", token, new
        {
            statusId = await IdByCode("/api/master/ticket-statuses", token, statusCode)
        });
}
