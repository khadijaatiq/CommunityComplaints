using OpenQA.Selenium;

namespace CommunityComplaints.UITests.Pages;

public sealed class CreateComplaintPage(IWebDriver browser, Uri baseUrl) : PageBase(browser, baseUrl)
{
    public CreateComplaintPage Open()
    {
        GoTo("/Complaints/Create");
        return this;
    }

    public CreateComplaintPage Fill(string title, string description, string category, string urgency)
    {
        Type(By.Id("Title"), title);
        Type(By.Id("Description"), description);
        Choose(By.Id("Category"), category);
        Choose(By.Id("Urgency"), urgency);
        return this;
    }

    /// <summary>Submits the form. On success the app moves to My Complaints; on errors it stays here.</summary>
    public void Submit() => ClickAndWaitForNextPage(Find(By.CssSelector("button[type=submit]")));

    public MyComplaintsPage SubmitExpectingSuccess()
    {
        Submit();
        return new MyComplaintsPage(Browser, BaseUrl);
    }
}
