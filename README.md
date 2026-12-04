# CommunityComplaints

[![CI](https://github.com/maryammustafa05/Community_Complaints/actions/workflows/ci.yml/badge.svg)](https://github.com/maryammustafa05/Community_Complaints/actions/workflows/ci.yml)
[![CD](https://github.com/maryammustafa05/Community_Complaints/actions/workflows/cd.yml/badge.svg)](https://github.com/maryammustafa05/Community_Complaints/actions/workflows/cd.yml)

ASP.NET Core MVC app (.NET 10, EF Core 10, SQL Server). Residents file complaints; Staff update, assign and resolve them.
Every change is built and tested automatically, and `main` only accepts green, reviewed code.

## Pipeline

```
push / pull request
   |
 Build (Release, locked restore) --- Docker image
   |
 Unit tests
   |
   +-- Integration tests (real SQL Server in Docker)
   +-- UI tests (Selenium, headless Chrome)
   |
 Coverage report (fails below the minimum) + Test report
   |
 merge to protected main --> CD: push image to ghcr.io (tag = commit SHA) --> staging --> smoke test
```

Job names (the required checks on `main`): `Build`, `Docker image`, `Unit tests`,
`Integration tests (SQL Server)`, `UI tests (Selenium, Chrome)`, `Coverage report`, `Test report`.

## Test pyramid

| Layer | Project | What it proves |
| --- | --- | --- |
| Unit | `tests/CommunityComplaints.UnitTests` | Business rules and services (in-memory DB, fake clock) |
| Integration | `tests/CommunityComplaints.IntegrationTests` | Whole app over HTTP on a real SQL Server (Testcontainers) |
| UI | `tests/CommunityComplaints.UITests` | Real user journeys in Chrome |

Three tests in `KnownBugTests.cs` are `Explicit`: they describe real bugs left in on purpose for the demo and show as "not run".

## Run it locally

Everything in Docker (SQL Server + app over HTTPS):

```powershell
docker compose up -d
```

Then open <https://localhost:8443> (accept the self-signed certificate warning). Stop with `docker compose down` (add `-v` to delete the database).

Without the app container: start only SQL Server (`docker compose up -d sqlserver`), then:

```powershell
dotnet tool restore
dotnet ef database update --project CommunityComplaints
dotnet run --project CommunityComplaints
```

Run the tests (integration tests need Docker running):

```powershell
dotnet test
```

Offline machine: restore from your offline package folder with
`dotnet restore --source <folder> -p:NuGetAudit=false`, then build and test with `--no-restore`.

## Delivery

Merging to `main` runs CI; if green, `.github/workflows/cd.yml` publishes the image to `ghcr.io`, deploys it to staging and smoke-tests it.
Rollback: Actions > CD > Run workflow > enter an earlier commit SHA.

## More

- [CONTRIBUTING.md](CONTRIBUTING.md) team workflow
- [docs/prepare-for-ci.md](docs/prepare-for-ci.md) how the app was made testable
- [docs/demo-script.md](docs/demo-script.md) supervisor demo
