using CommunityComplaints.Services;
using CommunityComplaints.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CommunityComplaints.Controllers
{
    // The controller only deals with HTTP: reading forms, the session, and choosing a view or redirect.
    // The account rules themselves live in AccountService.
    public class AccountController : Controller
    {
        private readonly IAccountService _accounts;

        public AccountController(IAccountService accounts)
        {
            _accounts = accounts;
        }

        // ================= REGISTER =================

        public IActionResult Register()
        {
            if (HttpContext.Session.GetInt32("UserId") != null)
                return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);
            model.Email = AccountService.NormalizeEmail(model.Email);

            switch (await _accounts.RegisterAsync(model))
            {
                case RegisterOutcome.EmailAlreadyExists:
                    ModelState.AddModelError("Email", "An account with this email already exists.");
                    return View(model);

                case RegisterOutcome.RoleNotFound:
                    ModelState.AddModelError("", "Role not found");
                    return View(model);

                case RegisterOutcome.RoleNotAllowed:
                    ModelState.AddModelError("Role", "Only residents can sign up here.");
                    return View(model);
            }

            TempData["Success"] = "Registration successful! Please log in.";
            return RedirectToAction("Login");
        }

        // ================= LOGIN =================

        public IActionResult Login()
        {
            if (HttpContext.Session.GetInt32("UserId") != null)
                return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _accounts.LoginAsync(model.Email, model.Password);

            switch (result.Outcome)
            {
                case LoginOutcome.InvalidCredentials:
                    ModelState.AddModelError("", "Invalid email or password");
                    return View(model);

                case LoginOutcome.AccountDeactivated:
                    ModelState.AddModelError("", "Your account has been deactivated. Please contact support.");
                    return View(model);
            }

            var user = result.User!;
            HttpContext.Session.SetInt32("UserId", user.UserId);
            HttpContext.Session.SetString("UserName", user.FullName);
            HttpContext.Session.SetInt32("RoleId", user.RoleId);

            return RedirectToAction("Index", "Home");
        }

        // ================= LOGOUT =================

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        // ================= FORGOT PASSWORD =================

        public IActionResult VerifyEmail()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmail(VerifyEmailViewModel model)
        {
            if (!ModelState.IsValid) return View(model);
            var user = await _accounts.FindByEmailAsync(model.Email);

            if (user == null)
            {
                ModelState.AddModelError("", "No account found with that email address");
                return View(model);
            }

            // KNOWN SECURITY ISSUE (left in on purpose for now): this sends the visitor straight to
            // ChangePassword with no proof that they own the email address, so anyone can reset
            // anyone's password. Plan: write a failing integration test first, then fix it.
            return RedirectToAction("ChangePassword", new { email = user.Email });
        }

        public IActionResult ChangePassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction("VerifyEmail");

            return View(new ChangePasswordViewModel { Email = email });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            switch (await _accounts.ChangePasswordAsync(model.Email, model.NewPassword))
            {
                case ChangePasswordOutcome.UserNotFound:
                    ModelState.AddModelError("", "User not found");
                    return View(model);

                case ChangePasswordOutcome.SameAsCurrentPassword:
                    ModelState.AddModelError("NewPassword", "New password cannot be the same as your current password");
                    return View(model);
            }

            TempData["Success"] = "Password changed successfully. Please log in.";
            return RedirectToAction("Login");
        }
    }
}
