using CommunityComplaints.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Respawn;
using Respawn.Graph;
using Testcontainers.MsSql;

namespace CommunityComplaints.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the real application in memory (WebApplicationFactory) on top of a real SQL Server
/// running in a throwaway Docker container (Testcontainers).
///
/// One factory, and so one container, is shared by every test in the "Integration" collection:
/// starting SQL Server takes about 15 seconds, so doing it once keeps the suite fast.
/// Respawn empties the data tables before each test, so tests never see each other's data.
/// </summary>
public sealed class CommunityComplaintsAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // The same image as docker-compose.yml, so local runs, tests and CI all use one SQL Server version.
    public const string SqlServerImage = "mcr.microsoft.com/mssql/server:2022-latest";

    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder(SqlServerImage).Build();
    private Respawner? _respawner;

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();

        // Use our own database name instead of "master", where the app's tables do not belong.
        ConnectionString = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "CommunityComplaintsTests",
        }.ConnectionString;

        // Build the schema exactly the way production does: by running the EF Core migrations.
        // This also runs the SeedReferenceData migration (roles and departments).
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();
        }

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            // Keep the migration history and the reference data the migrations seeded.
            TablesToIgnore = [new Table("__EFMigrationsHistory"), new Table("Roles"), new Table("Departments")],
            WithReseed = true,
        });
    }

    /// <summary>Deletes all test data (users, complaints, ...) so the next test starts clean.</summary>
    public async Task ResetDatabaseAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Point the app at the container instead of the SQLEXPRESS database in appsettings.json.
        // The value is read lazily, after InitializeAsync has set it.
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseEnvironment("Development");

        // Keep the test output readable: only warnings and errors from the app, not every SQL command.
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Warning");
    }

    /// <summary>
    /// A browser-like client: it keeps cookies (the login session and the anti-forgery cookie),
    /// talks HTTPS (the session cookie is Secure-only), and does NOT follow redirects,
    /// so tests can check where the app sends the user.
    /// </summary>
    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true,
    });

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }
}
