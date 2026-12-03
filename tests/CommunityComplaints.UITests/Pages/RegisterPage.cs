using OpenQA.Selenium;

namespace CommunityComplaints.UITests.Pages;

public sealed class RegisterPage(IWebDriver browser, Uri baseUrl) : PageBase(browser, baseUrl)
{
    public RegisterPage Open()
    {
        GoTo("/Account/Register");
        return this;
    }

    public LoginPage RegisterAsResident(string fullName, string email, string password)
    {
        Type(By.Id("Name"), fullName);
        Type(By.Id("Email"), email);
        Type(By.Id("UnitNumber"), "A-204");
        Choose(By.Id("Role"), "Resident");
        Type(By.Id("Password"), password);
        Type(By.Id("ConfirmPassword"), password);
        ClickAndWaitForNextPage(Find(By.CssSelector("button[type=submit]")));
        return new LoginPage(Browser, BaseUrl);
    }
}
