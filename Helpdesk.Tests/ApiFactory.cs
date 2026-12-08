using Helpdesk.Persistence.Contexts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.Tests;

// Starts the real API in memory on a throw-away SQLite database, so the tests never touch SQL Server.
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin-Test-Pass1";

    // An in-memory SQLite database lives as long as this connection stays open.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ApiFactory()
    {
        // Program.cs reads these while it starts, so they are set before the host is built.
        Environment.SetEnvironmentVariable("JwtSettings__Key", "test-only-signing-key-0123456789-0123456789-0123456789");
        Environment.SetEnvironmentVariable("SeedAdmin__Email", AdminEmail);
        Environment.SetEnvironmentVariable("SeedAdmin__Password", AdminPassword);
        Environment.SetEnvironmentVariable("Hangfire__Enabled", "false");
        Environment.SetEnvironmentVariable("RateLimiting__AuthRequestsPerMinute", "100000");

        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development: the first admin is created from the SeedAdmin settings above.
        builder.UseEnvironment("Development");

        builder.ConfigureTestServices(services =>
        {
            var sqlServer = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<HelpdeskDbContext>)
                         || d.ServiceType == typeof(IDbContextOptionsConfiguration<HelpdeskDbContext>))
                .ToList();

            foreach (var descriptor in sqlServer)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<HelpdeskDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
