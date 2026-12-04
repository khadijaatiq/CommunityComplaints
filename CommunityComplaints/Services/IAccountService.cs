using CommunityComplaints.Models;
using CommunityComplaints.ViewModels;

namespace CommunityComplaints.Services;

public enum RegisterOutcome
{
    Succeeded,
    EmailAlreadyExists,
    RoleNotFound,
    RoleNotAllowed,
}

public enum LoginOutcome
{
    Succeeded,
    InvalidCredentials,
    AccountDeactivated,
}

public sealed record LoginResult(LoginOutcome Outcome, User? User = null);

public enum ChangePasswordOutcome
{
    Succeeded,
    UserNotFound,
    SameAsCurrentPassword,
}

/// <summary>Registration, login and password changes. Controllers call this; tests can fake it.</summary>
public interface IAccountService
{
    Task<RegisterOutcome> RegisterAsync(RegisterViewModel model);

    Task<LoginResult> LoginAsync(string email, string password);

    Task<User?> FindByEmailAsync(string email);

    Task<ChangePasswordOutcome> ChangePasswordAsync(string email, string newPassword);
}
