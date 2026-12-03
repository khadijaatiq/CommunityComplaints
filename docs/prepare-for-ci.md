# Preparing CommunityComplaints for CI

This branch gets the app ready for an automated CI pipeline (GitHub Actions running unit,
integration and Selenium UI tests). It does not add the tests or the pipeline yet. It makes the
app *testable*: a clean repository, a database that can start from nothing, and business rules
that tests can call directly.

The behaviour of the app is unchanged. The same 17-step HTTP smoke test (register, log in,
file a complaint, staff updates, assignment, cancel, forgot password) was run against the old
and new code on SQL Server in Docker, and gave identical results.

## What changed and why

### 1. Repository tidy-up

| Change | Why |
| --- | --- |
| Regenerated `.gitignore` | It contained unresolved merge-conflict markers (`<<<<<<< HEAD`), so it was not working properly. |
| Removed `CommunityComplaints/Views.rar` | A zip of the views was committed next to the real views. Archives do not belong in Git. |
| Added `global.json` | Pins the .NET 10 SDK so every machine and the CI runner build with the same SDK. |
| Added `Directory.Build.props` | Settings for every project: nullable checks, **warnings treated as errors**, and NuGet lock files. |
| Added `Directory.Packages.props` | Central package management: each NuGet version is set once. Also pins safe versions of three indirect packages that had known vulnerabilities (`System.Security.Cryptography.Pkcs`, `NuGet.Packaging`, `NuGet.Protocol`). |
| Added `packages.lock.json` | Records the exact package versions, so CI restores exactly what was tested. |
| Added `.editorconfig` | Basic formatting rules shared by every editor and by `dotnet format`. |
| Fixed 11 nullable warnings in the view models | Needed once warnings fail the build. |

### 2. A database that can start from nothing

Tests and CI always start from an empty database. Before this change, registering on an empty
database failed with "Role not found", because nothing created the roles.

- New migration `SeedReferenceData` inserts the roles **Staff (ID 1)** and **Resident (ID 2)**,
  and four departments: Maintenance, Security, Sanitation and Utilities (rename them if you like).
- It only inserts rows that are missing, so it is safe on your existing local database.
- The role IDs are fixed because the code checks them. `Models/RoleIds.cs` now names them, so
  code says `roleId == RoleIds.Staff` instead of `roleId == 1`.
- The connection string comes only from configuration. CI and tests override it with the
  environment variable `ConnectionStrings__DefaultConnection`.
- `docker-compose.yml` runs SQL Server 2022 in Docker, the same image the tests will use.
- `dotnet-tools.json` pins the `dotnet-ef` tool, so `dotnet tool restore` installs the right version.

**Why keep SQL Server instead of switching database?** The app and its migration are written
for SQL Server. SQL Server 2022 runs as a Linux container, which works on GitHub's Ubuntu
runners. Switching databases would add risk and teach nothing about CI.

### 3. Business rules moved into services

Before, each controller action read the session, applied the rules and saved to the database in
one method, so the rules could only be tested through HTTP. Now:

| File | Role |
| --- | --- |
| `Services/ComplaintRules.cs` | The complaint rules as plain C#: allowed statuses, urgencies and categories, title and description lengths, comment checks, and which status changes are allowed. No database, so unit tests run in milliseconds. |
| `Services/ComplaintService.cs` | Creates and changes complaints (status, urgency, department, assignment, comments, cancel) using those rules. |
| `Services/AccountService.cs` | Registration, login and password change: unique emails, BCrypt hashing, deactivated accounts, "new password must differ". |
| `Services/OperationResult.cs` | How a service says "done", "not found", "forbidden" or "invalid, because…" without knowing about MVC. |
| `Controllers/*` | Now only handle HTTP: read the form and session, call a service, choose a view or redirect. |

The services sit behind interfaces (`IComplaintService`, `IAccountService`) and are registered in
`Program.cs`. They use `TimeProvider` instead of `DateTime.Now`, so a test can fix "now" and
check dates exactly. Read-only queries that build the views stay in the controllers for now.

`Program.cs` also ends with `public partial class Program { }`. This lets the test projects start
the real app with `WebApplicationFactory<Program>`.

### 4. HTTPS for the UI tests

The session cookie is set with `SecurePolicy = Always`, so browsers only send it over HTTPS, and
`UseHttpsRedirection` sends HTTP visitors to HTTPS. The production setting stays as it is: it is
correct. Instead, the UI tests will run the app the way users see it, over HTTPS:

- Create the .NET development certificate once: `dotnet dev-certs https`
  (on the CI runner this is one pipeline step).
- Start the app with an HTTPS address, for example `ASPNETCORE_URLS=https://localhost:7260`.
- Tell Chrome to accept the development certificate with the `AcceptInsecureCertificates` option.

Verified: the app runs over HTTPS against SQL Server in Docker, login works, and the session
cookie is marked `Secure`.

## How to run it locally

**Option A, your current setup (Windows, SQL Server Express).** Nothing changes: the connection
string in `appsettings.json` still points at `.\SQLEXPRESS`. Run once:

```
dotnet tool restore
dotnet ef database update --project CommunityComplaints
```

**Option B, SQL Server in Docker (any OS, the same as CI).**

```
docker compose up -d
```

Then set the connection string for your terminal session.

PowerShell:

```
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=CommunityComplaintDB;User Id=sa;Password=Dev_Passw0rd!;TrustServerCertificate=True"
```

bash:

```
export ConnectionStrings__DefaultConnection="Server=localhost,1433;Database=CommunityComplaintDB;User Id=sa;Password=Dev_Passw0rd!;TrustServerCertificate=True"
```

Then:

```
dotnet tool restore
dotnet ef database update --project CommunityComplaints
dotnet run --project CommunityComplaints --launch-profile https
```

## Problems found that tests should catch

These were found while preparing the branch and are left unchanged on purpose. Each makes a good
"test first, watch it fail, fix it, watch it pass" story for the demo.

1. **Anyone can reset anyone's password.** "Forgot password" goes straight from entering an email
   to choosing a new password, with no emailed code or link.
2. **"Forbidden" crashes with a 500 error.** `Forbid()` needs an authentication scheme and the app
   has none (it uses its own session login). A resident who opens the staff complaint list, or posts
   a staff-only form, gets a server error instead of 403 Forbidden.
3. **Anyone can register as Staff.** The registration form offers a Role drop-down with Staff in it.
4. **The "back" link on a complaint's Details page is wrong.** `Views/Complaints/Details.cshtml`
   treats role 2 (Resident) as staff, and links to actions that do not exist (`All`) or are staff-only (`Index`).
5. **Other controllers still use `DateTime.Now`** (Announcements, Ratings, Users, ResolutionStages).
   They work, but they are worth moving to `TimeProvider` when you add tests for them.

## What comes next

1. Create the three test projects under `tests/` (unit, integration, UI).
2. Unit tests for `ComplaintRules` and the services.
3. Integration tests with `WebApplicationFactory<Program>` and a SQL Server container (Testcontainers).
4. The GitHub Actions workflow, step by step, as described in the project plan.
