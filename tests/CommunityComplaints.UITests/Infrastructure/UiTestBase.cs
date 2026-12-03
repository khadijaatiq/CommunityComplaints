using CommunityComplaints.Models;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace CommunityComplaints.UITests.Infrastructure;

/// <summary>
/// Base class for UI tests: opens a fresh headless Chrome for every test (so no cookies leak between
/// tests), and saves a screenshot when a test fails, so you can see what the browser saw.
/// </summary>
[Collection(UiCollection.Name)]
public abstract class UiTestBase : IAsyncLifetime
{
    protected const string Password = "Passw0rd!";

    protected UiTestBase(UiAppFactory app)
    {
        App = app;

        var options = new ChromeOptions { AcceptInsecureCertificates = true }; // our test certificate is self-signed
        options.AddArgument("--headless=new");          // no window: works on CI servers and in Docker
        options.AddArgument("--window-size=1366,900");  // a laptop-sized screen, so the layout is the desktop one
        options.AddArgument("--no-sandbox");            // needed when Chrome runs as root in a container
        options.AddArgument("--disable-dev-shm-usage"); // containers often have a tiny /dev/shm
        Browser = new ChromeDriver(options);
    }

    protected UiAppFactory App { get; }

    protected IWebDriver Browser { get; }

    /// <summary>A unique email per test, so tests never collide even though they share one database.</summary>
    protected static string UniqueEmail(string name) => $"{name}.{Guid.NewGuid():N}@example.com";

    protected Task<User> AddResidentAsync(string fullName = "Sara Ahmed") =>
        App.AddUserAsync(fullName, UniqueEmail("resident"), RoleIds.Resident, Password);

    protected Task<User> AddStaffAsync(string fullName = "Bilal Khan") =>
        App.AddUserAsync(fullName, UniqueEmail("staff"), RoleIds.Staff, Password);

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync()
    {
        try
        {
            if (TestContext.Current.TestState?.Result == TestResult.Failed)
                SaveScreenshot();
        }
        finally
        {
            Browser.Quit();
        }
        return ValueTask.CompletedTask;
    }

    private void SaveScreenshot()
    {
        // CI sets UI_SCREENSHOTS_DIR so the pictures land in the uploaded TestResults folder.
        // Locally they go next to the test program: bin/Debug/net10.0/TestResults/screenshots.
        var folder = Environment.GetEnvironmentVariable("UI_SCREENSHOTS_DIR")
            ?? Path.Combine(AppContext.BaseDirectory, "TestResults", "screenshots");
        Directory.CreateDirectory(folder);
        var name = TestContext.Current.TestMethod?.MethodName ?? "unknown-test";
        var file = Path.Combine(folder, $"{name}.png");
        ((ITakesScreenshot)Browser).GetScreenshot().SaveAsFile(file);
        Console.WriteLine($"Screenshot of the failed test saved to {file}");
    }
}
