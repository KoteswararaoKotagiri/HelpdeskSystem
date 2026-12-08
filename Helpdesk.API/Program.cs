using Helpdesk.API.Extensions;
using Helpdesk.Infrastructure.Hubs;
using Helpdesk.Application.Configuration;
using Helpdesk.Application.Interfaces;
using Helpdesk.Infrastructure.Authentication;
using Helpdesk.Infrastructure.BackgroundJobs;
using Helpdesk.Infrastructure.Email;
using Helpdesk.Infrastructure.Sla;
using Helpdesk.Persistence.Jobs;
using Helpdesk.Infrastructure.Notifications;
using Helpdesk.Infrastructure.Storage;
using Helpdesk.Persistence.Contexts;
using Helpdesk.Persistence.Seed;
using Helpdesk.Persistence.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Serilog: simple console + rolling file logging (sinks ship with Serilog.AspNetCore).
builder.Host.UseSerilog((context, configuration) => configuration
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("Logs/log-.txt", rollingInterval: RollingInterval.Day));

#region Services

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));

// One error format for the whole API: RFC 7807 problem details ({ title, status, detail }).
builder.Services.AddProblemDetails();

// Upload rules and the password rule are settings (appsettings.json: "Uploads", "PasswordPolicy").
// The screens read them from GET /api/settings/client, so they are never copied into code.
builder.Services.Configure<UploadSettings>(builder.Configuration.GetSection("Uploads"));
builder.Services.Configure<PasswordPolicySettings>(builder.Configuration.GetSection("PasswordPolicy"));

// Let the web server accept a request as large as the biggest allowed upload (plus room for the form itself).
var maxRequestBytes = (builder.Configuration.GetValue("Uploads:MaxFileSizeMb", 10) + 1) * 1024L * 1024L;
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxRequestBytes);
builder.Services.Configure<IISServerOptions>(options => options.MaxRequestBodySize = maxRequestBytes);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxRequestBytes);

builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();

// CORS: allowed origins come from configuration (Cors:AllowedOrigins). AllowCredentials + explicit origins are required for SignalR.
const string AngularCorsPolicy = "AngularClient";
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy(AngularCorsPolicy, policy => policy
        .WithOrigins(corsOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));

// Slow down password guessing: sign-in and sign-up are limited per IP address
// (the "auth" policy, used by AuthController).
var authRequestsPerMinute = builder.Configuration.GetValue("RateLimiting:AuthRequestsPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authRequestsPerMinute,
            Window = TimeSpan.FromMinutes(1)
        }));
});

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1",
        new OpenApiInfo
        {
            Title = "Helpdesk API",
            Version = "v1"
        });

    options.AddSecurityDefinition("Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter JWT Token"
        });

    options.AddSecurityRequirement(
        new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<INotificationService,NotificationService>();
builder.Services.AddScoped<IFileStorageService,LocalFileStorageService>();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddScoped<IMasterDataService, MasterDataService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();

// Email notifications: bind settings and select the provider from configuration.
builder.Services.Configure<EmailSettings>(
    builder.Configuration.GetSection("EmailSettings"));

var emailProvider = builder.Configuration["EmailSettings:Provider"];
if (string.Equals(emailProvider, "SendGrid", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddHttpClient<IEmailSender, SendGridEmailSender>();
}
else
{
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
}

builder.Services.AddScoped<IEmailNotificationService, EmailNotificationService>();

// SLA engine: policies bound from configuration; calculator is stateless, service is scoped.
builder.Services.Configure<SlaSettings>(
    builder.Configuration.GetSection("SlaSettings"));
builder.Services.AddSingleton<ISlaCalculator, SlaCalculator>();
builder.Services.AddScoped<ISlaService, SlaService>();

// Background jobs: register the job services, then wire up Hangfire (storage/server/retry).
builder.Services.AddScoped<ISlaMonitoringJob, SlaMonitoringJob>();
builder.Services.AddScoped<IReminderEmailJob, ReminderEmailJob>();
builder.Services.AddScoped<IDailyReportJob, DailyReportJob>();
builder.Services.AddScoped<ICleanupJob, CleanupJob>();
builder.Services.AddScoped<IScheduledNotificationJob, ScheduledNotificationJob>();
builder.Services.AddHangfireBackgroundJobs(builder.Configuration);
builder.Services.AddDbContext<HelpdeskDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// The JWT signing key is a secret, so it is not in appsettings.json.
var jwtSettings = builder.Configuration
    .GetSection("JwtSettings")
    .Get<JwtSettings>() ?? new JwtSettings();

if (Encoding.UTF8.GetByteCount(jwtSettings.Key) < 32)
{
    throw new InvalidOperationException(
        "JwtSettings:Key is missing or shorter than 32 characters. " +
        "On a developer machine run: dotnet user-secrets set \"JwtSettings:Key\" \"<long random text>\" --project Helpdesk.API. " +
        "In production set the JwtSettings__Key environment variable.");
}

builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection("JwtSettings"));
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtSettings.Issuer,
                ValidAudience = jwtSettings.Audience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtSettings.Key))
            };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken =
                    context.Request.Query["access_token"];

                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) &&
                    path.StartsWithSegments("/hubs/notifications"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },

            // A token stops working as soon as its user is deactivated or given a different role,
            // instead of staying valid until it expires.
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;

                var db = context.HttpContext.RequestServices
                    .GetRequiredService<HelpdeskDbContext>();

                var currentRole =
                    Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                        ? await db.Users
                            .Where(u => u.Id == userId && u.IsActive)
                            .Select(u => u.Role.Name)
                            .FirstOrDefaultAsync()
                        : null;

                if (currentRole is null ||
                    currentRole != principal?.FindFirstValue(ClaimTypes.Role))
                {
                    context.Fail("This sign-in is no longer valid.");
                }
            }
        };
    });

#endregion

var app = builder.Build();

#region Seed Data

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider
        .GetRequiredService<HelpdeskDbContext>();

    // SQL Server: create the database and apply any pending migrations automatically on startup.
    // Any other provider (the in-memory database used by the tests) builds the tables from the model.
    if (context.Database.IsSqlServer())
    {
        await context.Database.MigrateAsync();
    }
    else
    {
        await context.Database.EnsureCreatedAsync();
    }

    await DbInitializer.SeedAsync(context);

    // The first admin is created on a developer machine only, with the password kept in
    // user-secrets (SeedAdmin:Password). In production the admin comes from Scripts/helpdesk_seed.sql.
    if (app.Environment.IsDevelopment())
    {
        await DbInitializer.SeedAdminAsync(
            context,
            app.Configuration["SeedAdmin:Email"],
            app.Configuration["SeedAdmin:Password"],
            app.Logger);
    }
}

#endregion

#region Middleware

// Global error handling: unhandled errors and empty error replies (401, 403, 404...) all go out
// as problem details, with no stack trace.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI();
}

// Only force HTTPS outside development so the local HTTP profile (port 5220) works without a dev cert.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// No UseStaticFiles on purpose: uploaded files are private and are only sent by the ticket download endpoint.

app.UseCors(AngularCorsPolicy);

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

// Hangfire dashboard + recurring job registration. Dashboard is open in Development,
// Admin-only otherwise.
app.UseHangfireBackgroundJobs(app.Configuration, app.Environment.IsDevelopment());

app.MapControllers();

#endregion
app.MapHub<NotificationHub>("/hubs/notifications");
app.Run();

// Lets the test project start the API in memory (WebApplicationFactory<Program>).
public partial class Program
{
}
