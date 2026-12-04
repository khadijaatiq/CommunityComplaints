using OpenQA.Selenium;

namespace CommunityComplaints.UITests.Pages;

/// <summary>The staff page for one complaint: status, urgency, department and assignment.</summary>
public sealed class ManageComplaintPage(IWebDriver browser, Uri baseUrl) : PageBase(browser, baseUrl)
{
    public ManageComplaintPage Open(int complaintId)
    {
        GoTo($"/Complaints/Manage/{complaintId}");
        return this;
    }

    /// <summary>The coloured status label under the title, for example "In Progress".</summary>
    public string StatusBadge => Find(By.CssSelector(".cc-card .badge")).Text;

    public ManageComplaintPage ChangeStatusTo(string visibleStatus)
    {
        var form = Find(By.CssSelector("form[action='/Complaints/UpdateStatus']"));
        Choose(By.CssSelector("form[action='/Complaints/UpdateStatus'] select[name=status]"), visibleStatus);
        ClickAndWaitForNextPage(form.FindElement(By.CssSelector("button[type=submit]")));
        return this;
    }

    public ManageComplaintPage AssignTo(string staffName)
    {
        var form = Find(By.CssSelector("form[action='/Complaints/Assign']"));
        Choose(By.CssSelector("form[action='/Complaints/Assign'] select[name=staffId]"), staffName);
        ClickAndWaitForNextPage(form.FindElement(By.CssSelector("button[type=submit]")));
        return this;
    }
}
