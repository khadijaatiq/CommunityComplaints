using CommunityComplaints.Models;
using CommunityComplaints.Services;
using CommunityComplaints.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CommunityComplaints.UnitTests.Services;

/// <summary>AccountService: registration, login and password changes.</summary>
public sealed class AccountServiceTests : IDisposable
{
    private const string Password = "Passw0rd!";

    private readonly ServiceTestContext _ctx = new();
    private readonly AccountService _service;

    public AccountServiceTests() => _service = new AccountService(_ctx.Db, _ctx.Clock);

    public void Dispose() => _ctx.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static RegisterViewModel Registration(string email, string role = "Resident") => new()
    {
        Name = "Sara Ahmed",
        Email = email,
        Role = role,
        UnitNumber = "  A-204 ",
        Phone = "   ",
        Password = Password,
        ConfirmPassword = Password,
    };

    // ---------- Register ----------

    [Fact]
    public async Task Register_stores_a_normalised_email_a_bcrypt_hash_and_the_current_time()
    {
        var outcome = await _service.RegisterAsync(Registration("  Sara@Example.COM "));

        outcome.ShouldBe(RegisterOutcome.Succeeded);
        var user = await _ctx.Db.Users.SingleAsync(Ct);
        user.Email.ShouldBe("sara@example.com");
        user.RoleId.ShouldBe(RoleIds.Resident);
        user.IsActive.ShouldBeTrue();
        user.CreatedAt.ShouldBe(_ctx.Now);
        user.UnitNumber.ShouldBe("A-204");
        user.Phone.ShouldBeNull("a blank optional field is stored as null");
        user.PasswordHash.ShouldStartWith("$2"); // a BCrypt hash, never the password itself
        BCrypt.Net.BCrypt.Verify(Password, user.PasswordHash).ShouldBeTrue();
    }

    [Fact]
    public async Task Register_refuses_an_email_that_differs_only_in_case()
    {
        _ctx.AddUser("sara@example.com", RoleIds.Resident);

        var outcome = await _service.RegisterAsync(Registration("SARA@example.com"));

        outcome.ShouldBe(RegisterOutcome.EmailAlreadyExists);
        (await _ctx.Db.Users.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task Register_with_a_role_that_does_not_exist_is_refused()
    {
        var outcome = await _service.RegisterAsync(Registration("sara@example.com", role: "Admin"));

        outcome.ShouldBe(RegisterOutcome.RoleNotFound);
        (await _ctx.Db.Users.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Register_as_staff_is_refused_because_only_residents_can_sign_up()
    {
        var outcome = await _service.RegisterAsync(Registration("intruder@example.com", role: "Staff"));

        outcome.ShouldNotBe(RegisterOutcome.Succeeded);
        (await _ctx.Db.Users.CountAsync(Ct)).ShouldBe(0, "staff accounts are created by staff, never by the public form");
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_succeeds_with_the_right_password_whatever_the_email_case()
    {
        _ctx.AddUser("sara@example.com", RoleIds.Resident);

        var result = await _service.LoginAsync(" Sara@Example.com ", Password);

        result.Outcome.ShouldBe(LoginOutcome.Succeeded);
        result.User.ShouldNotBeNull().Email.ShouldBe("sara@example.com");
    }

    [Fact]
    public async Task Login_gives_the_same_answer_for_a_wrong_password_and_an_unknown_email()
    {
        _ctx.AddUser("sara@example.com", RoleIds.Resident);

        var wrongPassword = await _service.LoginAsync("sara@example.com", "Wrong_Passw0rd!");
        var unknownEmail = await _service.LoginAsync("nobody@example.com", Password);

        // The same outcome, so an attacker cannot use the login form to find out which emails exist.
        wrongPassword.ShouldBe(new LoginResult(LoginOutcome.InvalidCredentials));
        unknownEmail.ShouldBe(new LoginResult(LoginOutcome.InvalidCredentials));
    }

    [Fact]
    public async Task A_deactivated_account_cannot_log_in_even_with_the_right_password()
    {
        _ctx.AddUser("sara@example.com", RoleIds.Resident, isActive: false);

        var result = await _service.LoginAsync("sara@example.com", Password);

        result.Outcome.ShouldBe(LoginOutcome.AccountDeactivated);
        result.User.ShouldBeNull();
    }

    // ---------- Change password ----------

    [Fact]
    public async Task Changing_the_password_replaces_the_hash()
    {
        _ctx.AddUser("sara@example.com", RoleIds.Resident);

        var outcome = await _service.ChangePasswordAsync("sara@example.com", "N3w_Passw0rd!");

        outcome.ShouldBe(ChangePasswordOutcome.Succeeded);
        (await _service.LoginAsync("sara@example.com", "N3w_Passw0rd!")).Outcome.ShouldBe(LoginOutcome.Succeeded);
        (await _service.LoginAsync("sara@example.com", Password)).Outcome.ShouldBe(LoginOutcome.InvalidCredentials);
    }

    [Fact]
    public async Task The_new_password_must_differ_from_the_current_one()
    {
        _ctx.AddUser("sara@example.com", RoleIds.Resident);

        var outcome = await _service.ChangePasswordAsync("sara@example.com", Password);

        outcome.ShouldBe(ChangePasswordOutcome.SameAsCurrentPassword);
    }

    [Fact]
    public async Task Changing_the_password_of_an_unknown_email_reports_user_not_found()
    {
        (await _service.ChangePasswordAsync("nobody@example.com", "N3w_Passw0rd!")).ShouldBe(ChangePasswordOutcome.UserNotFound);
    }
}
