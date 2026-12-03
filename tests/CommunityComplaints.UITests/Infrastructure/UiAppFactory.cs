using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CommunityComplaints.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace CommunityComplaints.UITests.Infrastructure;

/// <summary>
/// Runs the real app on a real HTTPS port (Kestrel), backed by SQL Server in a Docker container,
/// so a real Chrome browser can open it. Shared by every UI test (see <see cref="UiCollection"/>).
///
/// Why HTTPS: the app's session cookie is marked Secure, so the browser only sends it over HTTPS.
/// Over plain HTTP, login would appear to work but the next page would forget the user.
/// The certificate is generated here on the fly, so no "dotnet dev-certs" setup is needed;
/// Chrome is told to accept it (see <see cref="UiTestBase"/>).
/// </summary>
public sealed class UiAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private string _connectionString = string.Empty;

    /// <summary>The address Chrome opens, for example https://127.0.0.1:54321/.</summary>
    public Uri BaseUrl { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();
        _connectionString = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "CommunityComplaintsUiTests",
        }.ConnectionString;

        // Listen on a free port (0 = let the OS choose) on 127.0.0.1, over HTTPS only.
        var certificate = CreateSelfSignedCertificate();
        UseKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
        StartServer();
        BaseUrl = ClientOptions.BaseAddress;

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseEnvironment("Development");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
    }

    /// <summary>Adds a user straight to the database, so tests can start already registered.</summary>
    public async Task<User> AddUserAsync(string fullName, string email, int roleId, string password)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User
        {
            FullName = fullName,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            RoleId = roleId,
            IsActive = true,
            CreatedAt = DateTime.Now,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public async Task<Complaint> AddComplaintAsync(int residentId, string title)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var complaint = new Complaint
        {
            Title = title,
            Description = "Water drips from the kitchen tap all night long.",
            Category = "Plumbing",
            Urgency = "Medium",
            Status = "Open",
            ResidentId = residentId,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now,
        };
        db.Complaints.Add(complaint);
        await db.SaveChangesAsync();
        return complaint;
    }

    public async Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static X509Certificate2 CreateSelfSignedCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        // Export and reload so the private key is usable by Kestrel on Windows as well as Linux.
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), password: null);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }
}
