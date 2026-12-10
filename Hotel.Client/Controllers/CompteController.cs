using Hotel.Client.Models;
using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Client.Controllers;

public class CompteController : Controller
{
    private readonly HotelDbContext _context;
    private readonly PasswordHasher<Utilisateur> _passwordHasher = new();

    public CompteController(HotelDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public IActionResult Inscription()
    {
        return View(new InscriptionClientl());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Inscription(InscriptionClientl model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var emailNormalise = model.Email.Trim();

        var exists = await _context.Utilisateurs
            .AnyAsync(u => u.Email == emailNormalise);

        if (exists)
        {
            ModelState.AddModelError(nameof(model.Email), "Un compte existe déjà avec cette adresse e-mail.");
            return View(model);
        }

        var telephoneComplet = $"{model.IndicatifPays} {model.Telephone}".Trim();

        var client = new Hotel.Core.Models.Client
        {
            Nom = model.Nom.Trim(),
            Prenom = model.Prenom.Trim(),
            Email = emailNormalise,
            Telephone = telephoneComplet,
            EstActif = true,
            DateCreation = DateTime.UtcNow,
            Cin = model.Cin?.Trim() ?? string.Empty,
            Adresse = model.Adresse?.Trim() ?? string.Empty,
            Nationalite = model.Pays?.Trim() ?? string.Empty
        };

        client.MotDePasseHash = _passwordHasher.HashPassword(client, model.MotDePasse);

        _context.Clients.Add(client);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Votre compte a été créé avec succès.";
        return RedirectToAction(nameof(Connexion));
    }

    [HttpGet]
    public IActionResult Connexion()
    {
        return View(new Connexion());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Connexion(Connexion model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var emailNormalise = model.Email.Trim();

        var utilisateur = await _context.Utilisateurs
            .FirstOrDefaultAsync(u => u.Email == emailNormalise);

        if (utilisateur == null || string.IsNullOrEmpty(utilisateur.MotDePasseHash))
        {
            ModelState.AddModelError(string.Empty, "Adresse e-mail ou mot de passe incorrect.");
            return View(model);
        }

        if (!utilisateur.EstActif)
        {
            ModelState.AddModelError(string.Empty, "Ce compte est désactivé.");
            return View(model);
        }

        var result = _passwordHasher.VerifyHashedPassword(utilisateur, utilisateur.MotDePasseHash, model.MotDePasse);

        if (result == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Adresse e-mail ou mot de passe incorrect.");
            return View(model);
        }

        HttpContext.Session.SetInt32("ClientId", utilisateur.Id);
        HttpContext.Session.SetString("ClientNomComplet", $"{utilisateur.Prenom} {utilisateur.Nom}".Trim());

        TempData["SuccessMessage"] = $"Bienvenue {utilisateur.Prenom} {utilisateur.Nom}".Trim();
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Deconnexion()
    {
        HttpContext.Session.Remove("ClientId");
        HttpContext.Session.Remove("ClientNomComplet");
        return RedirectToAction("Index", "Home");
    }
}