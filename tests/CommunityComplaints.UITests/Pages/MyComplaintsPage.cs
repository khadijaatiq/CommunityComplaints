using OpenQA.Selenium;

namespace CommunityComplaints.UITests.Pages;

public sealed class MyComplaintsPage(IWebDriver browser, Uri baseUrl) : PageBase(browser, baseUrl)
{
    public MyComplaintsPage Open()
    {
        GoTo("/Complaints/MyComplaints");
        return this;
    }

    /// <summary>The whole visible text of the list, to check that a complaint appears in it.</summary>
    public string ListText => Find(By.CssSelector("main, body")).Text;

    /// <summary>Clicks the complaint's Cancel button and accepts the browser's "Cancel this complaint?" dialog.</summary>
    public MyComplaintsPage Cancel(int complaintId)
    {
        var oldPage = Browser.FindElement(By.TagName("html"));
        Find(By.CssSelector($"form[action='/Complaints/Cancel/{complaintId}'] button")).Click();
        Browser.SwitchTo().Alert().Accept();
        WaitUntil(_ => IsStale(oldPage));
        return this;
    }
}
