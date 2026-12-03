using CommunityComplaints.UITests.Infrastructure;
using CommunityComplaints.UITests.Pages;
using Microsoft.EntityFrameworkCore;

namespace CommunityComplaints.UITests;

/// <summary>
/// The two key journeys from the plan: a resident files a complaint, and staff work on it.
/// Every click goes through a real Chrome, the real app and a real SQL Server.
/// </summary>
public sealed class ComplaintJourneyTests(UiAppFactory app) : UiTestBase(app)
{
    [Fact]
    public async Task A_resident_files_a_complaint_and_sees_it_in_their_list()
    {
        var resident = await AddResidentAsync();
        new LoginPage(Browser, App.BaseUrl).Open().LogInAs(resident.Email, Password);
        var title = $"Broken gate lock {Guid.NewGuid():N}"[..30];

        var list = new CreateComplaintPage(Browser, App.BaseUrl).Open()
            .Fill(title, "The main gate lock is broken and the gate stays open at night.", "Lock Issue", "High")
            .SubmitExpectingSuccess();

        list.SuccessMessage.ShouldContain("Complaint submitted successfully");
        list.ListText.ShouldContain(title);
    }

    [Fact]
    public async Task A_too_short_title_is_shown_next_to_the_field()
    {
        var resident = await AddResidentAsync();
        new LoginPage(Browser, App.BaseUrl).Open().LogInAs(resident.Email, Password);

        var form = new CreateComplaintPage(Browser, App.BaseUrl).Open()
            .Fill("Gate", "The main gate lock is broken and the gate stays open at night.", "Lock Issue", "High");
        form.Submit();

        form.ErrorText.ShouldContain("Title must be at least 5 characters");
        form.CurrentPath.ShouldBe("/Complaints/Create");
    }

    [Fact]
    public async Task A_resident_can_cancel_an_open_complaint_after_confirming()
    {
        var resident = await AddResidentAsync();
        var complaint = await App.AddComplaintAsync(resident.UserId, "Leaking kitchen tap");
        new LoginPage(Browser, App.BaseUrl).Open().LogInAs(resident.Email, Password);

        var list = new MyComplaintsPage(Browser, App.BaseUrl).Open().Cancel(complaint.ComplaintId);

        list.SuccessMessage.ShouldContain("Complaint cancelled");
        var saved = await App.QueryDbAsync(db => db.Complaints.AsNoTracking().SingleAsync(c => c.ComplaintId == complaint.ComplaintId));
        saved.Status.ShouldBe("Cancelled");
    }

    [Fact]
    public async Task Staff_assign_a_complaint_and_mark_it_resolved()
    {
        var resident = await AddResidentAsync();
        var complaint = await App.AddComplaintAsync(resident.UserId, "No water since morning");
        var staff = await AddStaffAsync("Bilal Khan");
        new LoginPage(Browser, App.BaseUrl).Open().LogInAs(staff.Email, Password);
        var manage = new ManageComplaintPage(Browser, App.BaseUrl).Open(complaint.ComplaintId);

        manage.AssignTo("Bilal Khan");
        manage.SuccessMessage.ShouldContain("Staff assigned successfully");
        manage.StatusBadge.ShouldBe("In Progress", "assigning staff starts work on an open complaint");

        manage.ChangeStatusTo("Resolved");
        manage.SuccessMessage.ShouldContain("Status updated successfully");
        manage.StatusBadge.ShouldBe("Resolved");
    }
}
