using OpenQA.Selenium;

namespace CommunityComplaints.UITests.Pages;

public sealed class LoginPage(IWebDriver browser, Uri baseUrl) : PageBase(browser, baseUrl)
{
    public LoginPage Open()
    {
        GoTo("/Account/Login");
        return this;
    }

    public HomePage LogInAs(string email, string password)
    {
        Type(By.Id("Email"), email);
        Type(By.Id("Password"), password);
        ClickAndWaitForNextPage(Find(By.CssSelector("button[type=submit]")));
        return new HomePage(Browser, BaseUrl);
    }
}
