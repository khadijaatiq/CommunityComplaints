using System.Net;
using CommunityComplaints.IntegrationTests.Infrastructure;
using CommunityComplaints.Models;

namespace CommunityComplaints.IntegrationTests;

/// <summary>
/// Registration and login through the real HTTP endpoints, the real MVC pipeline
/// (model binding, validation, anti-forgery, session) and a real SQL Server.
/// </summary>
public sealed class AccountTests(CommunityComplaintsAppFactory factory) : IntegrationTestBase(factory)
{
    private static Dictionary<string, string> RegistrationForm(string email) => new()
    {
        ["Name"] = "Sara Ahmed",
        ["Email"] = email,
        ["UnitNumber"] = "A-204",
        ["Phone"] = "+92 300 1234567",
        ["Role"] = "Resident",
        ["Password"] = ValidPassword,
        ["ConfirmPassword"] = ValidPassword,
    };

    [Fact]
    public async Task Register_saves_a_resident_with_a_hashed_password_and_redirects_to_login()
    {
        var browser = Factory.CreateBrowser();

        var response = await browser.SubmitFormAsync("/Account/Register", RegistrationForm("  Sara@Example.com "));

        response.ShouldRedirectTo("/Account/Login");
        var user = await QueryDbAsync(db => FindUserAsync(db, "sara@example.com"));
        user.ShouldNotBeNull("the email is stored trimmed and in lower case");
        user.RoleId.ShouldBe(RoleIds.Resident);
        user.IsActive.ShouldBeTrue();
        user.PasswordHash.ShouldNotBe(ValidPassword, "passwords must never be stored in plain text");
        BCrypt.Net.BCrypt.Verify(ValidPassword, user.PasswordHash).ShouldBeTrue();
    }

    [Fact]
    public async Task Register_with_an_email_that_is_already_used_shows_an_error()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident);
        var browser = Factory.CreateBrowser();

        var response = await browser.SubmitFormAsync("/Account/Register", RegistrationForm("sara@example.com"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, "the form is shown again with an error");
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("An account with this email already exists.");
        (await QueryDbAsync(db => Task.FromResult(db.Users.Count()))).ShouldBe(1);
    }

    [Fact]
    public async Task Register_with_a_weak_password_is_rejected_by_validation()
    {
        var form = RegistrationForm("sara@example.com");
        form["Password"] = form["ConfirmPassword"] = "password";
        var browser = Factory.CreateBrowser();

        var response = await browser.SubmitFormAsync("/Account/Register", form);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Password must have at least one uppercase letter");
        (await QueryDbAsync(db => FindUserAsync(db, "sara@example.com"))).ShouldBeNull();
    }

    [Fact]
    public async Task Login_with_the_right_password_starts_a_session()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident);

        var browser = await LoggedInBrowserAsync("sara@example.com");

        // A page that needs a logged-in user now opens instead of redirecting to the login page.
        var myComplaints = await browser.GetAsync("/Complaints/MyComplaints", Ct);
        myComplaints.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_with_a_wrong_password_shows_a_generic_error()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident);
        var browser = Factory.CreateBrowser();

        var response = await browser.SubmitFormAsync("/Account/Login", new()
        {
            ["Email"] = "sara@example.com",
            ["Password"] = "Wrong_Passw0rd!",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Invalid email or password");
    }

    [Fact]
    public async Task Login_to_a_deactivated_account_is_refused()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident, isActive: false);
        var browser = Factory.CreateBrowser();

        var response = await browser.SubmitFormAsync("/Account/Login", new()
        {
            ["Email"] = "sara@example.com",
            ["Password"] = ValidPassword,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Your account has been deactivated.");
    }

    [Fact]
    public async Task A_post_without_an_anti_forgery_token_is_rejected()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident);
        var browser = Factory.CreateBrowser();

        // A forged cross-site request: correct fields, but no token from our own form.
        var response = await browser.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "sara@example.com",
            ["Password"] = ValidPassword,
        }), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        await AddUserAsync("sara@example.com", RoleIds.Resident);
        var browser = await LoggedInBrowserAsync("sara@example.com");

        (await browser.GetAsync("/Account/Logout", Ct)).ShouldRedirectTo("/Account/Login");

        (await browser.GetAsync("/Complaints/MyComplaints", Ct)).ShouldRedirectTo("/Account/Login");
    }
}
