using System.Net;
using CommunityComplaints.IntegrationTests.Infrastructure;
using CommunityComplaints.Models;
using Microsoft.EntityFrameworkCore;

namespace CommunityComplaints.IntegrationTests;

/// <summary>
/// The main complaint journeys: a resident files and cancels complaints, staff review and update them.
/// Each test checks both the HTTP response and what really ended up in SQL Server.
/// </summary>
public sealed class ComplaintTests(CommunityComplaintsAppFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task A_visitor_who_is_not_logged_in_is_sent_to_the_login_page()
    {
        var browser = Factory.CreateBrowser();

        (await browser.GetAsync("/Complaints/MyComplaints", Ct)).ShouldRedirectTo("/Account/Login");
        (await browser.GetAsync("/Complaints/Index", Ct)).ShouldRedirectTo("/Account/Login");
    }

    [Fact]
    public async Task A_resident_can_file_a_complaint_and_see_it_in_their_list()
    {
        var resident = await AddUserAsync("sara@example.com", RoleIds.Resident);
        var browser = await LoggedInBrowserAsync("sara@example.com");

        var response = await browser.SubmitFormAsync("/Complaints/Create", new()
        {
            ["Title"] = "Broken gate lock",
            ["Description"] = "The main gate lock is broken and the gate stays open at night.",
            ["Category"] = "Lock Issue",
            ["Urgency"] = "High",
            ["DepartmentId"] = "",
        });

        response.ShouldRedirectTo("/Complaints/MyComplaints");

        var saved = await QueryDbAsync(db => db.Complaints.AsNoTracking().SingleAsync(Ct));
        saved.Title.ShouldBe("Broken gate lock");
        saved.ResidentId.ShouldBe(resident.UserId);
        saved.Status.ShouldBe("Open", "every new complaint starts as Open");

        var list = await browser.GetStringAsync("/Complaints/MyComplaints", Ct);
        list.ShouldContain("Broken gate lock");
    }

    [Fact]
    public async Task A_complaint_with_a_too_short_title_is_not_saved()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident);
        var browser = await LoggedInBrowserAsync("sara@example.com");

        var response = await browser.SubmitFormAsync("/Complaints/Create", new()
        {
            ["Title"] = "Gate",
            ["Description"] = "The main gate lock is broken and the gate stays open at night.",
            ["Category"] = "Lock Issue",
            ["Urgency"] = "High",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the form is shown again with the error");
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Title must be at least 5 characters");
        (await QueryDbAsync(db => db.Complaints.CountAsync(Ct))).ShouldBe(0);
    }

    [Fact]
    public async Task Staff_see_complaints_from_every_resident()
    {
        var sara = await AddUserAsync("sara@example.com", RoleIds.Resident);
        var omar = await AddUserAsync("omar@example.com", RoleIds.Resident);
        await AddComplaintAsync(sara.UserId, title: "Leaking kitchen tap");
        await AddComplaintAsync(omar.UserId, title: "No water since morning");
        await AddUserAsync("staff@example.com", RoleIds.Staff);
        var browser = await LoggedInBrowserAsync("staff@example.com");

        var html = await browser.GetStringAsync("/Complaints/Index", Ct);

        html.ShouldContain("Leaking kitchen tap");
        html.ShouldContain("No water since morning");
    }

    [Fact]
    public async Task Staff_can_change_the_status_of_a_complaint()
    {
        var resident = await AddUserAsync("sara@example.com", RoleIds.Resident);
        var complaint = await AddComplaintAsync(resident.UserId);
        await AddUserAsync("staff@example.com", RoleIds.Staff);
        var browser = await LoggedInBrowserAsync("staff@example.com");

        var response = await browser.SubmitFormAsync(
            $"/Complaints/Manage/{complaint.ComplaintId}",
            new() { ["id"] = complaint.ComplaintId.ToString(), ["status"] = "InProgress" },
            postUrl: "/Complaints/UpdateStatus");

        response.ShouldRedirectTo($"/Complaints/Manage/{complaint.ComplaintId}");
        var saved = await QueryDbAsync(db => db.Complaints.AsNoTracking().SingleAsync(Ct));
        saved.Status.ShouldBe("InProgress");
    }

    [Fact]
    public async Task A_resident_can_cancel_their_own_open_complaint()
    {
        var resident = await AddUserAsync("sara@example.com", RoleIds.Resident);
        var complaint = await AddComplaintAsync(resident.UserId);
        var browser = await LoggedInBrowserAsync("sara@example.com");

        var response = await browser.SubmitFormAsync(
            "/Complaints/MyComplaints",
            new() { ["id"] = complaint.ComplaintId.ToString() },
            postUrl: "/Complaints/Cancel");

        response.ShouldRedirectTo("/Complaints/MyComplaints");
        var saved = await QueryDbAsync(db => db.Complaints.AsNoTracking().SingleAsync(Ct));
        saved.Status.ShouldBe("Cancelled");
    }

    [Fact]
    public async Task A_resolved_complaint_cannot_be_cancelled()
    {
        var resident = await AddUserAsync("sara@example.com", RoleIds.Resident);
        var complaint = await AddComplaintAsync(resident.UserId, status: "Resolved");
        var browser = await LoggedInBrowserAsync("sara@example.com");

        // The page hides the Cancel button for resolved complaints, so post the request directly,
        // as a hand-crafted request would. Any of the user's forms supplies a valid anti-forgery token.
        await browser.SubmitFormAsync(
            "/Complaints/Create",
            new() { ["id"] = complaint.ComplaintId.ToString() },
            postUrl: "/Complaints/Cancel");

        var saved = await QueryDbAsync(db => db.Complaints.AsNoTracking().SingleAsync(Ct));
        saved.Status.ShouldBe("Resolved");
    }
}
