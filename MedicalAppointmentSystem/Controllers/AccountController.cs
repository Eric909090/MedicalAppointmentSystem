using MedicalAppointmentSystem.Data;
using MedicalAppointmentSystem.Models.ViewModels;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Controllers;

/// <summary>ASP.NET Identity login, patient self-registration and logout.</summary>
public class AccountController : Controller
{
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly UserManager<IdentityUser> _users;

    public AccountController(SignInManager<IdentityUser> signIn, UserManager<IdentityUser> users)
    {
        _signIn = signIn;
        _users = users;
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) =>
        View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _signIn.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
            return LocalRedirect(Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl! : Url.Action("Index", "Home")!);

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "This account is locked after too many failed attempts. Try again in a few minutes."
            : "Invalid e-mail or password.");
        return View(model);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register() => View(new RegisterViewModel());

    /// <summary>Public registration always creates a Patient. Admin accounts are seeded, never self-registered.</summary>
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = new IdentityUser { UserName = model.Email, Email = model.Email };
        var created = await _users.CreateAsync(user, model.Password);
        if (!created.Succeeded)
        {
            foreach (var e in created.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }

        await _users.AddToRoleAsync(user, AppRoles.Patient);
        await _signIn.SignInAsync(user, isPersistent: false);
        TempData["Success"] = "Welcome! Your patient account is ready. Pick a time slot to book a consultation.";
        return RedirectToAction("Index", "Slots");
    }

    /// <summary>Starts "Sign in with Google" (only available when Google keys are configured).</summary>
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> GoogleSignIn(string? returnUrl = null)
    {
        var schemes = await _signIn.GetExternalAuthenticationSchemesAsync();
        if (!schemes.Any(s => s.Name == GoogleDefaults.AuthenticationScheme)) return NotFound();

        var redirectUrl = Url.Action(nameof(ExternalLoginCallback), new { returnUrl });
        var properties = _signIn.ConfigureExternalAuthenticationProperties(GoogleDefaults.AuthenticationScheme, redirectUrl);
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    /// <summary>
    /// Back from Google: sign in the linked Identity account, or create one (role Patient) the first time,
    /// so Google users get an Identity id and role like everyone else (needed for the API's JWT).
    /// </summary>
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
    {
        var target = Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action("Index", "Home")!;
        var info = remoteError is null ? await _signIn.GetExternalLoginInfoAsync() : null;
        if (info is null)
        {
            TempData["Error"] = "Google sign-in was cancelled or failed. Please try again.";
            return RedirectToAction(nameof(Login));
        }

        var signedIn = await _signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        if (signedIn.Succeeded) return LocalRedirect(target);
        if (signedIn.IsLockedOut)
        {
            TempData["Error"] = "This account is locked. Try again in a few minutes.";
            return RedirectToAction(nameof(Login));
        }

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["Error"] = "Google did not share an e-mail address, so no account could be created.";
            return RedirectToAction(nameof(Login));
        }

        var user = await _users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var created = await _users.CreateAsync(user);
            if (!created.Succeeded)
            {
                TempData["Error"] = string.Join(" ", created.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Login));
            }
            await _users.AddToRoleAsync(user, AppRoles.Patient);
        }

        var linked = await _users.AddLoginAsync(user, info);
        if (!linked.Succeeded)
        {
            TempData["Error"] = string.Join(" ", linked.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Login));
        }

        await _signIn.SignInAsync(user, isPersistent: false);
        return LocalRedirect(target);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
