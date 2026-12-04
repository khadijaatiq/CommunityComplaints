using CommunityComplaints.Health;
using CommunityComplaints.Models;
using CommunityComplaints.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ✅ Add services
builder.Services.AddControllersWithViews();

// ✅ Add DB
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
// The connection string comes only from configuration, so each environment can supply its own:
// appsettings.json locally, or the ConnectionStrings__DefaultConnection environment variable
// in CI and in tests (pointing at a SQL Server container).

// Business rules live in services, so they can be unit tested without a web server.
// TimeProvider replaces DateTime.Now so tests can control "now".
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IComplaintService, ComplaintService>();
builder.Services.AddScoped<IAccountService, AccountService>();

// Health endpoint for deployments and monitoring: GET /health answers "Healthy" (200) when the app
// is running and can reach its database, and "Unhealthy" (503) when it cannot.
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

// ✅ ADD SESSION
// FIX 6: Configure session with timeout and security options.
// Default AddSession() had no expiry and no HttpOnly flag.
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;       // not accessible via JavaScript
    options.Cookie.IsEssential = true;    // required for GDPR compliance
    options.Cookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.Always;
});

var app = builder.Build();

// In Docker (local docker compose and the staging deploy) the database starts empty, so the app
// applies any pending EF Core migrations itself when Database__MigrateOnStartup=true.
// Off by default: local runs and the tests manage the database themselves.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // ✅ ADD THIS (missing)

app.UseRouting();

// ✅ ENABLE SESSION HERE
app.UseSession();

app.UseAuthorization();

// ✅ SET DEFAULT ROUTE TO ACCOUNT REGISTER
app.MapHealthChecks("/health");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Register}/{id?}");

app.Run();

// Makes the Program class visible to the test projects, so WebApplicationFactory<Program>
// can start the real app in integration and UI tests.
public partial class Program { }
