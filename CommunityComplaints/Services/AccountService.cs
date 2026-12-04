using CommunityComplaints.Models;
using CommunityComplaints.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CommunityComplaints.Services;

/// <summary>
/// The account rules: unique emails, BCrypt password hashing, blocking deactivated users,
/// and refusing a new password that equals the current one.
/// </summary>
public sealed class AccountService(AppDbContext context, TimeProvider time) : IAccountService
{
    /// <summary>Emails are stored and compared trimmed and in lower case.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLower();

    public async Task<RegisterOutcome> RegisterAsync(RegisterViewModel model)
    {
        var email = NormalizeEmail(model.Email);

        if (await context.Users.AnyAsync(u => u.Email.ToLower() == email))
            return RegisterOutcome.EmailAlreadyExists;

        var role = await context.Roles.FirstOrDefaultAsync(r => r.Name == model.Role);
        if (role == null)
            return RegisterOutcome.RoleNotFound;

        // Public sign-up creates residents only; staff accounts are created by staff.
        if (role.RoleId != RoleIds.Resident)
            return RegisterOutcome.RoleNotAllowed;

        context.Users.Add(new User
        {
            FullName = model.Name,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password),
            UnitNumber = string.IsNullOrWhiteSpace(model.UnitNumber) ? null : model.UnitNumber.Trim(),
            Phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim(),
            RoleId = role.RoleId,
            IsActive = true,
            CreatedAt = time.GetLocalNow().DateTime,
        });

        await context.SaveChangesAsync();
        return RegisterOutcome.Succeeded;
    }

    public async Task<LoginResult> LoginAsync(string email, string password)
    {
        var normalized = NormalizeEmail(email);
        var user = await context.Users.FirstOrDefaultAsync(u => u.Email == normalized);

        // The same message for "no such user" and "wrong password", so attackers cannot discover which emails exist.
        if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return new LoginResult(LoginOutcome.InvalidCredentials);

        if (!user.IsActive)
            return new LoginResult(LoginOutcome.AccountDeactivated);

        return new LoginResult(LoginOutcome.Succeeded, user);
    }

    public Task<User?> FindByEmailAsync(string email) =>
        context.Users.FirstOrDefaultAsync(u => u.Email == email);

    public async Task<ChangePasswordOutcome> ChangePasswordAsync(string email, string newPassword)
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null)
            return ChangePasswordOutcome.UserNotFound;

        if (BCrypt.Net.BCrypt.Verify(newPassword, user.PasswordHash))
            return ChangePasswordOutcome.SameAsCurrentPassword;

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await context.SaveChangesAsync();
        return ChangePasswordOutcome.Succeeded;
    }
}
