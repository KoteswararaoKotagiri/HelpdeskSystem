# HelpDesk

A small help desk: employees raise tickets, an admin assigns them, support engineers work them to the end.

- **API:** ASP.NET Core 9 (projects `Helpdesk.API`, `.Application`, `.Domain`, `.Infrastructure`, `.Persistence`), EF Core 9, SQL Server, JWT sign-in, SignalR, Hangfire.
- **UI:** Angular 18 with Angular Material. It lives in its own repo, `angular-helpdesk`.

## Roles

| Role | Can do |
|---|---|
| Employee | Sign up, raise tickets, see and comment on their own tickets, add files, see the history. |
| Support Engineer | See tickets assigned to them and unassigned ones, take an unassigned ticket, change status, reply, add internal notes. |
| Admin | Everything above for all tickets, assign tickets, manage users and all master data, see audit logs, jobs and email settings. |

Everyone who signs up is an Employee. Only an admin can give another role.

## Main features

- Ticket flow: **Open → Assigned → In Progress → Resolved → Closed**. A resolved ticket can go back to In Progress. Steps cannot be skipped.
- The due date comes from the SLA hours of the ticket's priority.
- Comments, internal notes (staff only), file attachments and a full history on every ticket.
- Live notifications when a ticket changes.
- Admin screens: users, roles, departments, categories, priorities, statuses, audit logs, background jobs, email settings.
- Deleting master data is a soft delete: old tickets keep showing it.

## Setup on a new computer

**1. Install**

- .NET 9 SDK
- Node.js 20 or newer
- SQL Server LocalDB (it comes with Visual Studio) or any SQL Server

**2. Get the code.** There are two repos; the UI goes inside the API folder.

```
git clone https://github.com/KoteswararaoKotagiri/HelpdeskSystem.git
cd HelpdeskSystem
git clone https://github.com/KoteswararaoKotagiri/angular-helpdesk.git
```

**3. Download the packages**

```
dotnet restore
cd angular-helpdesk
npm install
cd ..
```

**4. Set the secrets.** They are stored on your computer by user-secrets, never in a file of this repo.

```
dotnet user-secrets set "JwtSettings:Key" "<at-least-32-random-characters>" --project Helpdesk.API
dotnet user-secrets set "SeedAdmin:Password" "<password-for-the-first-admin>" --project Helpdesk.API
```

The second one is only needed when the app creates the database (step 6, way A).

**5. Connection string.** `ConnectionStrings:DefaultConnection` in `Helpdesk.API/appsettings.json` points at LocalDB. For another SQL Server, change its `Server=` part, or keep it out of the file:

```
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=<server-name>;Database=HelpdeskDb;Trusted_Connection=True;TrustServerCertificate=True" --project Helpdesk.API
```

**6. Create the database.** Pick one way.

- **A. Let the app do it.** Start the API (step 7). It creates `HelpdeskDb`, the tables, the starting data and the first admin.
- **B. Run the scripts.** Create an empty database, then run `Scripts/helpdesk_schema.sql` and `Scripts/helpdesk_seed.sql`, in that order. Both are safe to run again.

**7. Run it,** in two terminals.

```
dotnet run --project Helpdesk.API --launch-profile http
```

```
cd angular-helpdesk
npm start
```

| What | Address |
|---|---|
| API | http://localhost:5220 (Swagger at `/swagger` in Development; Hangfire at `/hangfire`, admin only outside Development) |
| UI | http://localhost:4200 |

If port 4200 is busy, run `npx ng serve --port 4300`. Both addresses are in `Cors:AllowedOrigins`.
In Visual Studio use the `http` launch profile, not IIS Express.

**8. Sign in.** The admin email is `admin@helpdesk.com`. The password is not in this repo:

- way A: it is the `SeedAdmin:Password` you set in step 4;
- way B: the owner of this repo keeps it privately. Ask them, then change it under **My profile**.

## Settings

All in `Helpdesk.API/appsettings.json`: connection string, allowed UI addresses (`Cors`), sign-in limits (`RateLimiting`), password rule (`PasswordPolicy`), upload size and file types (`Uploads`), email (`EmailSettings`), SLA (`SlaSettings`) and jobs (`Hangfire`). `Helpdesk.API/appsettings.Example.json` shows every setting with placeholder values. The UI address of the API is in `angular-helpdesk/src/environments`.

## Tests

```
dotnet test
cd angular-helpdesk && npx ng test --watch=false --browsers=ChromeHeadless
```

The API tests run on an in-memory database, so they need no SQL Server. `Scripts/e2e-api-check.ps1` checks the whole flow against a running API.

## Not built

Refresh tokens, email verification, forgot password, editing a ticket after it is raised.
