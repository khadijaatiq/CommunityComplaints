using CommunityComplaints.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace CommunityComplaints.UnitTests.Services;

/// <summary>
/// Everything a service test needs: a fresh in-memory database and a clock the test controls.
///
/// EF Core's InMemory provider keeps the data in a dictionary, so these tests need no SQL Server
/// and run in milliseconds. It does not check foreign keys or SQL behaviour: that is what the
/// integration tests (real SQL Server) are for.
/// </summary>
public sealed class ServiceTestContext : IDisposable
{
    /// <summary>The moment every test starts at: 1 December 2026, 09:00 (UTC).</summary>
    public static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    public ServiceTestContext()
    {
        Clock = new FakeTimeProvider(Start);
        Clock.SetLocalTimeZone(TimeZoneInfo.Utc); // the same result on every PC, whatever its time zone

        // A unique database name per test, so tests never share data.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        Db = new AppDbContext(options);

        // The reference data that the SeedReferenceData migration adds in a real database.
        Db.Roles.AddRange(
            new Role { RoleId = RoleIds.Staff, Name = "Staff" },
            new Role { RoleId = RoleIds.Resident, Name = "Resident" });
        Db.Departments.Add(new Department { DepartmentId = 1, Name = "Maintenance" });
        Db.SaveChanges();
    }

    public AppDbContext Db { get; }

    public FakeTimeProvider Clock { get; }

    /// <summary>"Now" as the services see it.</summary>
    public DateTime Now => Clock.GetLocalNow().DateTime;

    public User AddUser(string email, int roleId, bool isActive = true, string password = "Passw0rd!")
    {
        var user = new User
        {
            FullName = "Test User",
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            RoleId = roleId,
            IsActive = isActive,
            CreatedAt = Now,
        };
        Db.Users.Add(user);
        Db.SaveChanges();
        return user;
    }

    public Complaint AddComplaint(int residentId, string status = "Open")
    {
        var complaint = new Complaint
        {
            Title = "Leaking kitchen tap",
            Description = "Water drips from the kitchen tap all night long.",
            Category = "Plumbing",
            Urgency = "Medium",
            Status = status,
            ResidentId = residentId,
            CreatedAt = Now,
            UpdatedAt = Now,
        };
        Db.Complaints.Add(complaint);
        Db.SaveChanges();
        return complaint;
    }

    /// <summary>Reads a complaint again from the database, as a later request would.</summary>
    public Complaint Reload(Complaint complaint)
    {
        Db.ChangeTracker.Clear();
        return Db.Complaints.Single(c => c.ComplaintId == complaint.ComplaintId);
    }

    public void Dispose() => Db.Dispose();
}
