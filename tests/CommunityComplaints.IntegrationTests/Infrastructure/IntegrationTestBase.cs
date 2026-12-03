using CommunityComplaints.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CommunityComplaints.IntegrationTests.Infrastructure;

/// <summary>
/// Base class for integration tests: wipes the data before each test and offers helpers
/// to add users and to read the database directly when checking results.
/// </summary>
[Collection(IntegrationCollection.Name)]
public abstract class IntegrationTestBase(CommunityComplaintsAppFactory factory) : IAsyncLifetime
{
    /// <summary>A password that passes the registration rules.</summary>
    protected const string ValidPassword = "Passw0rd!";

    protected CommunityComplaintsAppFactory Factory { get; } = factory;

    /// <summary>Cancelled when the test run is stopped, so slow HTTP or database calls stop too.</summary>
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await Factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Adds a user straight to the database (faster than the registration form).</summary>
    protected async Task<User> AddUserAsync(string email, int roleId, string password = ValidPassword, bool isActive = true)
    {
        var user = new User
        {
            FullName = roleId == RoleIds.Staff ? "Test Staff" : "Test Resident",
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            RoleId = roleId,
            IsActive = isActive,
            CreatedAt = DateTime.Now,
        };
        await WithDbAsync(async db =>
        {
            db.Users.Add(user);
            await db.SaveChangesAsync();
        });
        return user;
    }

    /// <summary>Adds a complaint straight to the database.</summary>
    protected async Task<Complaint> AddComplaintAsync(int residentId, string title = "Leaking kitchen tap", string status = "Open")
    {
        var complaint = new Complaint
        {
            Title = title,
            Description = "Water drips from the kitchen tap all night long.",
            Category = "Plumbing",
            Urgency = "Medium",
            Status = status,
            ResidentId = residentId,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now,
        };
        await WithDbAsync(async db =>
        {
            db.Complaints.Add(complaint);
            await db.SaveChangesAsync();
        });
        return complaint;
    }

    /// <summary>Runs code against a fresh AppDbContext, to set up data or check what the app saved.</summary>
    protected async Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await query(db);
    }

    protected Task WithDbAsync(Func<AppDbContext, Task> action) =>
        QueryDbAsync(async db => { await action(db); return true; });

    /// <summary>Logs in through the real login form and returns the client holding the session cookie.</summary>
    protected async Task<HttpClient> LoggedInBrowserAsync(string email, string password = ValidPassword)
    {
        var browser = Factory.CreateBrowser();
        var response = await browser.SubmitFormAsync("/Account/Login", new()
        {
            ["Email"] = email,
            ["Password"] = password,
        });
        response.ShouldRedirectTo("/Home");
        return browser;
    }

    protected static Task<User?> FindUserAsync(AppDbContext db, string email) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email);
}
