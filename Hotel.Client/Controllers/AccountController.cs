using System.Security.Claims;
using Hotel.Client.Infrastructure;
using Hotel.Client.Models;
using Hotel.Core.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Client.Controllers;

public class AccountController(
    IAuthService auth,
    IClientAccountService accounts,
    ILogger<AccountController> logger) : Controller
{
    // ===== Login =====

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.GetClientId() is not null) return RedirectToLocal(returnUrl);
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            // Clients only (employees are refused), active accounts only
            var session = await auth.LoginClientAsync(model.Email, model.Password, HttpContext.RequestAborted);
            if (session is null)
            {
                ModelState.AddModelError(string.Empty,
                    "Adresse e-mail ou mot de passe incorrect, ou compte désactivé.");
                model.Password = "";
                return View(model);
            }

            var client = session.User;
            var claims = new List<Claim>
            {
                new(ClientClaims.ClientId, client.Id.ToString()),
                new(ClientClaims.SessionToken, session.SessionToken),
                new(ClaimTypes.Name, $"{client.Prenom} {client.Nom}".Trim()),
                new(ClaimTypes.Email, client.Email)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc = DateTime.SpecifyKind(session.ExpiresAtUtc, DateTimeKind.Utc)
                });

            TempData["Success"] = $"Bienvenue {client.Prenom} !";
            return RedirectToLocal(model.ReturnUrl);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Client login failed");
            ModelState.AddModelError(string.Empty, "Connexion impossible pour le moment. Veuillez réessayer.");
            return View(model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        var token = User.FindFirstValue(ClientClaims.SessionToken);
        try
        {
            if (!string.IsNullOrEmpty(token)) await auth.LogoutAsync(token);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Logout: could not revoke the session");
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Success"] = "Vous êtes déconnecté.";
        return RedirectToAction("Index", "Home");
    }

    // ===== Registration =====

    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.GetClientId() is not null) return RedirectToLocal(returnUrl);
        return View(new RegisterViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(ClearPasswords(model));

        try
        {
            await accounts.RegisterAsync(new ClientRegistration
            {
                Nom = model.Nom,
                Prenom = model.Prenom,
                Email = model.Email,
                Telephone = model.Telephone,
                Cin = model.Cin,
                Adresse = model.Adresse,
                Nationalite = model.Nationalite,
                MotDePasse = model.MotDePasse
            }, HttpContext.RequestAborted);
        }
        catch (ClientAccountException ex)
        {
            ModelState.AddModelError(ex.Field ?? string.Empty, ex.Message);
            return View(ClearPasswords(model));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Client registration failed");
            ModelState.AddModelError(string.Empty, "Inscription impossible pour le moment. Veuillez réessayer.");
            return View(ClearPasswords(model));
        }

        TempData["Success"] = "Votre compte a été créé. Vous pouvez maintenant vous connecter.";
        return RedirectToAction(nameof(Login), new { returnUrl = model.ReturnUrl });
    }

    // ===== My account =====

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var profile = await accounts.GetProfileAsync(CurrentClientId, HttpContext.RequestAborted);
        if (profile is null) return await ForceLogoutAsync();

        return View(new ProfileViewModel
        {
            Nom = profile.Nom,
            Prenom = profile.Prenom,
            Email = profile.Email,
            Telephone = profile.Telephone,
            Cin = profile.Cin,
            Adresse = profile.Adresse,
            Nationalite = profile.Nationalite,
            DateCreation = profile.DateCreation
        });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        try
        {
            await accounts.UpdateProfileAsync(CurrentClientId, new ClientProfile
            {
                Nom = model.Nom,
                Prenom = model.Prenom,
                Email = model.Email,
                Telephone = model.Telephone,
                Cin = model.Cin,
                Adresse = model.Adresse,
                Nationalite = model.Nationalite
            }, HttpContext.RequestAborted);
        }
        catch (ClientAccountException ex)
        {
            ModelState.AddModelError(ex.Field ?? string.Empty, ex.Message);
            return View(model);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Profile update failed");
            ModelState.AddModelError(string.Empty, "Enregistrement impossible pour le moment. Veuillez réessayer.");
            return View(model);
        }

        TempData["Success"] = "Vos informations ont été enregistrées.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize]
    [HttpGet]
    public IActionResult Password() => View(new ChangePasswordViewModel());

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Password(ChangePasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await accounts.ChangePasswordAsync(CurrentClientId, model.CurrentPassword, model.NewPassword,
                    HttpContext.RequestAborted);
                TempData["Success"] = "Votre mot de passe a été modifié.";
                return RedirectToAction(nameof(Index));
            }
            catch (ClientAccountException ex)
            {
                ModelState.AddModelError(ex.Field ?? string.Empty, ex.Message);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Password change failed");
                ModelState.AddModelError(string.Empty, "Modification impossible pour le moment. Veuillez réessayer.");
            }
        }

        return View(new ChangePasswordViewModel());
    }

    // ===== Helpers =====

    private int CurrentClientId => User.GetClientId() ?? 0;

    private async Task<IActionResult> ForceLogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Error"] = "Votre session a expiré. Veuillez vous reconnecter.";
        return RedirectToAction(nameof(Login));
    }

    private IActionResult RedirectToLocal(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Rooms");

    private static RegisterViewModel ClearPasswords(RegisterViewModel model)
    {
        model.MotDePasse = "";
        model.ConfirmationMotDePasse = "";
        return model;
    }
}
