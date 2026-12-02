using System.ComponentModel.DataAnnotations;
using BSC.Application.Abstractions;
using BSC.Application.Identity;
using BSC.Domain.Organization;
using BSC.Infrastructure.Persistence;
using BSC.Infrastructure.Security;
using BSC.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BSC.Web.Areas.Account.Controllers;

public sealed class LoginInputModel
{
    [Required(ErrorMessage = "Work email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid organizational email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
}

[Area("Account")]
public sealed class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    BscDbContext db,
    ICurrentUserContext currentUser,
    IBscPermissionCacheInvalidator cacheInvalidator,
    IMediator mediator) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? Redirect(returnUrl)
                : RedirectToAction("Index", "Dashboard", new { area = "BSC" });
        }
        ViewBag.ReturnUrl = returnUrl;
        return View(new LoginInputModel());
    }

    // ------------------------------------------------------------------
    // SSO / external identity (OpenID Connect: Microsoft Entra ID, Keycloak, AD FS...)
    // ------------------------------------------------------------------

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ExternalLogin(string provider = "OIDC", string? returnUrl = null)
    {
        var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Account",
            new { area = "Account", returnUrl });
        var properties = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (!string.IsNullOrWhiteSpace(remoteError))
        {
            ModelState.AddModelError(string.Empty, $"External identity provider error: {remoteError}");
            return View(nameof(Login), new LoginInputModel());
        }

        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info?.Principal is null)
        {
            ModelState.AddModelError(string.Empty, "The external sign-in session could not be confirmed. Try again.");
            return View(nameof(Login), new LoginInputModel());
        }

        // JIT provisioning happens in the OIDC OnTokenValidated handler; here we
        // resolve the freshly provisioned/existing user and complete the local sign-in.
        var email = info.Principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                    ?? info.Principal.FindFirst("preferred_username")?.Value;
        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError(string.Empty, "The identity provider did not return an email claim. Contact System Administration.");
            return View(nameof(Login), new LoginInputModel());
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "No account was provisioned for the external identity. Contact System Administration.");
            return View(nameof(Login), new LoginInputModel());
        }

        var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == user.EmployeeId);
        if (emp?.LifecycleStatus == EmployeeLifecycleStatus.Separated || emp?.Status == RecordStatus.Deleted)
        {
            ModelState.AddModelError(string.Empty, "This employee account has been separated/deactivated. Contact HR or System Administration.");
            return View(nameof(Login), new LoginInputModel());
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        cacheInvalidator.InvalidateUser(user.Id);
        HttpContext.Session.SetString("bsc:employeeId", user.EmployeeId);
        HttpContext.Session.SetString("bsc:signedInUtc", DateTime.UtcNow.ToString("O"));
        HttpContext.Session.SetString("bsc:externalProvider", info.LoginProvider ?? "OIDC");

        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction("Index", "Dashboard", new { area = "BSC" });
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ExternalLoginFailure()
    {
        ModelState.AddModelError(string.Empty, "External authentication failed. Try again or use your local account.");
        return View(nameof(Login), new LoginInputModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginInputModel model, string? returnUrl = null, CancellationToken ct = default)
    {
        ViewBag.ReturnUrl = returnUrl;

        if (!ModelState.IsValid)
            return View(model);

        var normalizedEmail = (model.Email ?? string.Empty).Trim().ToLowerInvariant();
        var user = await userManager.FindByEmailAsync(normalizedEmail);

        if (user is not null)
        {
            var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == user.EmployeeId, ct);
            if (emp?.LifecycleStatus == EmployeeLifecycleStatus.Separated || emp?.Status == RecordStatus.Deleted)
            {
                ModelState.AddModelError(string.Empty, "This employee account has been separated/deactivated. Contact HR or System Administration.");
                return View(model);
            }

            if (await userManager.IsLockedOutAsync(user))
            {
                ModelState.AddModelError(string.Empty, "Account is locked due to policy or repeated failed sign-in attempts. Please wait or contact an administrator.");
                return View(model);
            }
        }

        var result = await signInManager.PasswordSignInAsync(
            normalizedEmail,
            model.Password ?? string.Empty,
            isPersistent: model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (user is not null)
            {
                cacheInvalidator.InvalidateUser(user.Id);
                HttpContext.Session.SetString("bsc:employeeId", user.EmployeeId);
                HttpContext.Session.SetString("bsc:signedInUtc", DateTime.UtcNow.ToString("O"));
            }

            return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? Redirect(returnUrl)
                : RedirectToAction("Index", "Dashboard", new { area = "BSC" });
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Account locked after too many failed sign-in attempts. Try again in 15 minutes or request an admin unlock.");
        }
        else if (result.IsNotAllowed)
        {
            ModelState.AddModelError(string.Empty, "Sign-in is not allowed for this account. Confirm your email or contact System Administration.");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password. Please verify your credentials and try again.");
        }

        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var userId = userManager.GetUserId(User);
        if (!string.IsNullOrWhiteSpace(userId))
            cacheInvalidator.InvalidateUser(userId);

        HttpContext.Session.Clear();
        await signInManager.SignOutAsync();
        TempData["Success"] = "You have been signed out securely.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpGet]
    public IActionResult PermissionsJson()
    {
        return Json(new
        {
            isAuthenticated = currentUser.IsAuthenticated,
            employeeId = currentUser.EmployeeId.Value,
            fullName = currentUser.FullName,
            email = currentUser.Email,
            orgUnitId = currentUser.OrgUnitId,
            costCenterPrefix3 = currentUser.CostCenterPrefix3,
            persona = currentUser.DashboardPersona,
            roles = currentUser.Roles,
            permissions = currentUser.Permissions
        });
    }

    [BscPermission(BscPermissions.RbacCreate)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProvisionUser(ProvisionUserCommand cmd, CancellationToken ct)
    {
        var res = await mediator.Send(cmd, ct);
        TempData[res.IsSuccess ? "Success" : "Error"] = res.IsSuccess ? $"User {res.Value} provisioned." : res.Error;
        return RedirectToAction("Index", "OrgStructure", new { area = "Organization" });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLanguage(
        string lang,
        string? returnUrl = null,
        [FromServices] global::BSC.Web.Localization.IBscUiLocalizer? localizer = null,
        CancellationToken ct = default)
    {
        var normalized = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "am";
        Response.Cookies.Append(
            global::BSC.Web.Localization.HttpBscUiLocalizer.CookieName,
            normalized,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddYears(1)
            });

        if (User.Identity?.IsAuthenticated == true)
        {
            var calMode = localizer?.CurrentCalendarMode ?? CalendarDisplayMode.DualEthiopianGregorian;
            var bscLang = normalized == "en" ? BscLanguage.English : BscLanguage.Amharic;
            await mediator.Send(new global::BSC.Application.Configuration.SaveUserCalendarPreferenceCommand(calMode, bscLang), ct);
        }

        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction("Index", "Dashboard", new { area = "BSC" });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCalendarMode(
        string mode,
        string? returnUrl = null,
        [FromServices] global::BSC.Web.Localization.IBscUiLocalizer? localizer = null,
        CancellationToken ct = default)
    {
        var (cookieVal, parsedMode) = mode?.ToLowerInvariant() switch
        {
            "ec" => ("ec", CalendarDisplayMode.EthiopianPrimary),
            "gc" => ("gc", CalendarDisplayMode.GregorianPrimary),
            _ => ("dual", CalendarDisplayMode.DualEthiopianGregorian)
        };

        Response.Cookies.Append(
            global::BSC.Web.Localization.HttpBscUiLocalizer.CalendarCookieName,
            cookieVal,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddYears(1)
            });

        if (User.Identity?.IsAuthenticated == true)
        {
            var lang = localizer?.CurrentLanguage ?? BscLanguage.Amharic;
            await mediator.Send(new global::BSC.Application.Configuration.SaveUserCalendarPreferenceCommand(parsedMode, lang), ct);
        }

        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction("Index", "Dashboard", new { area = "BSC" });
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
