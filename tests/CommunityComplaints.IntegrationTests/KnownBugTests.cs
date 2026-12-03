using System.Net;
using CommunityComplaints.IntegrationTests.Infrastructure;
using CommunityComplaints.Models;

namespace CommunityComplaints.IntegrationTests;

/// <summary>
/// Tests that describe the CORRECT behaviour for bugs that are still in the app (see HANDOVER.md, "Bugs").
/// They fail today, so they are marked Explicit: a normal run (and CI) lists them as "not run" instead of red.
///
/// To see them fail:   dotnet test --project tests/CommunityComplaints.IntegrationTests -- --explicit only
/// To fix a bug:       fix the app, remove "Explicit = true" from its test, and watch CI go green.
/// </summary>
[Trait("Category", "KnownBug")]
public sealed class KnownBugTests(CommunityComplaintsAppFactory factory) : IntegrationTestBase(factory)
{
    [Fact(Explicit = true, DisplayName = "Bug 1: forgot-password must not let anyone reset another user's password")]
    public async Task Forgot_password_does_not_hand_out_a_reset_form_for_any_email()
    {
        await AddUserAsync("victim@example.com", RoleIds.Resident);
        var attacker = Factory.CreateBrowser();

        // The attacker only knows the victim's email address.
        var response = await attacker.SubmitFormAsync("/Account/VerifyEmail", new() { ["Email"] = "victim@example.com" });

        // Today the app redirects straight to the change-password form for that account.
        response.Headers.Location?.OriginalString.ShouldNotStartWith("/Account/ChangePassword", Case.Insensitive);
    }

    [Fact(Explicit = true, DisplayName = "Bug 2: a resident opening a staff-only page gets 403 Forbidden, not a 500 crash")]
    public async Task A_resident_opening_the_staff_complaint_list_gets_403()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident);
        var browser = await LoggedInBrowserAsync("sara@example.com");

        var response = await browser.GetAsync("/Complaints/Index", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact(Explicit = true, DisplayName = "Bug 3: the public registration form must not create Staff accounts")]
    public async Task Registering_as_staff_is_refused()
    {
        var browser = Factory.CreateBrowser();

        await browser.SubmitFormAsync("/Account/Register", new()
        {
            ["Name"] = "Not Really Staff",
            ["Email"] = "intruder@example.com",
            ["Role"] = "Staff",
            ["Password"] = ValidPassword,
            ["ConfirmPassword"] = ValidPassword,
        });

        var user = await QueryDbAsync(db => FindUserAsync(db, "intruder@example.com"));
        (user is null || user.RoleId != RoleIds.Staff).ShouldBeTrue("a visitor must not be able to make themselves Staff");
    }
}
