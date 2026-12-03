using OpenQA.Selenium;

namespace CommunityComplaints.UITests.Pages;

public sealed class HomePage(IWebDriver browser, Uri baseUrl) : PageBase(browser, baseUrl)
{
    /// <summary>The big title: "Welcome, Sara Ahmed" for residents, "Staff Dashboard" for staff.</summary>
    public string Heading => Find(By.CssSelector(".cc-page-title")).Text;
}
