using CommunityComplaints.UITests.Infrastructure;
using CommunityComplaints.UITests.Pages;

namespace CommunityComplaints.UITests;

/// <summary>What a visitor does first: register, sign in, and get a clear message when something is wrong.</summary>
public sealed class AccountJourneyTests(UiAppFactory app) : UiTestBase(app)
{
    [Fact]
    public void A_visitor_can_register_and_then_sign_in()
    {
        var email = UniqueEmail("sara");

        var login = new RegisterPage(Browser, App.BaseUrl).Open()
            .RegisterAsResident("Sara Ahmed", email, Password);

        login.SuccessMessage.ShouldContain("Registration successful");
        login.CurrentPath.ShouldBe("/Account/Login");

        var home = login.LogInAs(email, Password);

        home.Heading.ShouldBe("Welcome, Sara Ahmed");
    }

    [Fact]
    public async Task Signing_in_with_a_wrong_password_shows_an_error_and_stays_on_the_login_page()
    {
        var resident = await AddResidentAsync();
        var login = new LoginPage(Browser, App.BaseUrl).Open();

        login.LogInAs(resident.Email, "Wrong_Passw0rd!");

        login.ErrorText.ShouldContain("Invalid email or password");
        login.CurrentPath.ShouldBe("/Account/Login");
    }

    [Fact]
    public async Task Staff_land_on_the_staff_dashboard()
    {
        var staff = await AddStaffAsync();

        var home = new LoginPage(Browser, App.BaseUrl).Open().LogInAs(staff.Email, Password);

        home.Heading.ShouldBe("Staff Dashboard");
    }
}
