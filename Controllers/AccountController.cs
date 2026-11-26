using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Controllers;

public class AccountController : Controller
{
    private readonly IAccountService _accounts;
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IAccountService accounts, SignInManager<IdentityUser> signIn, ILogger<AccountController> logger)
    {
        _accounts = accounts;
        _signIn = signIn;
        _logger = logger;
    }

    // ---------- Register ----------
    [HttpGet, AllowAnonymous]
    public IActionResult Register() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new RegisterViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _accounts.RegisterAsync(model);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(e.Code is "DuplicateEmail" or "DuplicateUserName" ? nameof(model.Email) : "", e.Description);
            return View(model);
        }

        var user = await _signIn.UserManager.FindByEmailAsync(model.Email.Trim());
        if (user != null) await _signIn.SignInAsync(user, isPersistent: false);

        TempData["Success"] = $"Welcome aboard, {model.FullName.Trim()}! Your account is ready.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> IsEmailAvailable(string email) =>
        Json(await _accounts.IsEmailAvailableAsync(email));

    // ---------- Login / Logout ----------
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) =>
        User.Identity?.IsAuthenticated == true
            ? RedirectToAction("Index", "Home")
            : View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _signIn.PasswordSignInAsync(model.Email.Trim(), model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            TempData["Success"] = "You are now logged in.";
            return !string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl)
                ? LocalRedirect(model.ReturnUrl)
                : RedirectToAction("Index", "Home");
        }

        _logger.LogWarning("Failed login attempt from {Ip} (lockedOut: {LockedOut})",
            HttpContext.Connection.RemoteIpAddress, result.IsLockedOut);

        ModelState.AddModelError("", result.IsLockedOut
            ? "Too many failed attempts. Your account is locked for 5 minutes."
            : "Invalid email or password.");
        model.Password = "";
        return View(model);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        TempData["Info"] = "You have been logged out.";
        return RedirectToAction("Index", "Home");
    }

    // ---------- Profile ----------
    [HttpGet, Authorize]
    public async Task<IActionResult> Profile()
    {
        var profile = await _accounts.GetProfileAsync(CurrentIdentityId());
        if (profile == null) return RedirectToAction(nameof(Login));
        return View(profile);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var id = CurrentIdentityId();

        if (ModelState.IsValid)
        {
            var result = await _accounts.UpdateProfileAsync(id, model);
            if (result.Succeeded)
            {
                TempData["Success"] = "Profile updated.";
                return RedirectToAction(nameof(Profile));
            }
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
        }

        var current = await _accounts.GetProfileAsync(id);
        model.Email = current?.Email ?? "";
        model.MemberSince = current?.MemberSince;
        return View(model);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private string CurrentIdentityId() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}