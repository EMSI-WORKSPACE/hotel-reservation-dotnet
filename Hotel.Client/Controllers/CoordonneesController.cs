using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace Hotel.Client.Controllers;

public class CoordonneesController : Controller
{
    private readonly DbContext _context; // Remplace par ton DbContext (ex. HotelDbContext)

    public CoordonneesController(DbContext context) // Remplace par ton DbContext
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? type,
        int id,
        DateTime? dateArrivee,
        DateTime? dateDepart,
        int adultes = 2,
        int enfants = 0)
    {
        var arrivee = (dateArrivee ?? DateTime.Today.AddDays(1)).Date;
        var depart = (dateDepart.HasValue && dateDepart.Value.Date > arrivee)
            ? dateDepart.Value.Date
            : arrivee.AddDays(1);

        var model = new Reservation
        {
            TypeHebergement = string.IsNullOrWhiteSpace(type) ? "Chambre" : type.Trim(),
            HebergementId = id,
            DateArrivee = arrivee,
            DateDepart = depart,
            Adultes = Math.Clamp(adultes, 0, 5),
            Enfants = Math.Clamp(enfants, 0, 5)
        };
        model.SynchroniserNombrePersonnes();

        var found = await HydraterHebergementAsync(model, strictLookup: true);
        if (!found)
        {
            return NotFound();
        }

        RecalculerMontant(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(Reservation model)
    {
        await HydraterHebergementAsync(model, strictLookup: false);
        model.SynchroniserNombrePersonnes();
        RecalculerMontant(model);

        // Si tu n'utilises pas les Lignes dans ce flux, évite l'erreur Validate() sur NombrePersonnes
        if (model.NombrePersonnes <= 0 && (model.Adultes + model.Enfants) > 0)
        {
            model.NombrePersonnes = model.Adultes + model.Enfants;
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var clientId = HttpContext.Session.GetInt32("ClientId");
        if (clientId.HasValue && clientId.Value > 0)
        {
            model.ClientId = clientId.Value;
        }

        if (string.IsNullOrWhiteSpace(model.Reference))
        {
            model.Reference = $"PA-{DateTime.Now.Year}-{Random.Shared.Next(1, 10000):D4}";
        }

        model.DateCreation = DateTime.Now;
        model.Statut = StatutReservation.Confirmee;

        // Ajoute et sauvegarde via EF Core (adapte le DbSet selon ton DbContext, ex. _context.Set<Reservation>())
        _context.Set<Reservation>().Add(model);
        await _context.SaveChangesAsync();

        TempData["ConfirmationMessage"] =
            $"Réservation confirmée pour {model.TitreHebergement} ({model.NombreNuits} nuit(s) · {model.MontantTotal:N0} MAD).";

        return RedirectToAction(nameof(Confirmation), new { id = model.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(int id)
    {
        var reservation = await _context.Set<Reservation>()
            .Include(r => r.Lignes)
                .ThenInclude(l => l.Chambre)
                    .ThenInclude(c => c.TypeChambre)
                        .ThenInclude(t => t.Images)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reservation == null || string.IsNullOrWhiteSpace(reservation.Reference))
        {
            return RedirectToAction("Index", "Home");
        }

        using var generateur = new QRCodeGenerator();
        var donnees = generateur.CreateQrCode(reservation.Reference, QRCodeGenerator.ECCLevel.Q);
        var qr = new SvgQRCode(donnees);
        ViewBag.QrSvg = qr.GetGraphic(5, "#5b1630", "#ffffff");

        return View(reservation);
    }

    private static void RecalculerMontant(Reservation model)
    {
        var arrivee = model.DateArrivee == default ? DateTime.Today.AddDays(1).Date : model.DateArrivee.Date;
        var depart = (model.DateDepart == default || model.DateDepart.Date <= arrivee)
            ? arrivee.AddDays(1)
            : model.DateDepart.Date;

        model.DateArrivee = arrivee;
        model.DateDepart = depart;

        var nuits = Math.Max(1, (depart - arrivee).Days);
        if (model.MontantTotal <= 0 && model.Lignes.Count > 0)
        {
            model.MontantTotal = model.Lignes.Sum(l => l.PrixParNuit * nuits);
        }
    }

    private async Task<bool> HydraterHebergementAsync(Reservation model, bool strictLookup)
    {
        var chambre = await _context.Set<Chambre>()
            .Include(c => c.TypeChambre)
                .ThenInclude(t => t.Images)
            .Include(c => c.TypeChambre)
                .ThenInclude(t => t.Tarifs)
            .FirstOrDefaultAsync(c => c.Id == model.HebergementId);

        if (chambre == null)
        {
            return !strictLookup;
        }

        var typeNom = !string.IsNullOrWhiteSpace(chambre.TypeChambre?.Nom)
            ? chambre.TypeChambre!.Nom
            : (model.TypeHebergement ?? "Chambre");

        model.TypeHebergement = typeNom;
        model.HebergementId = chambre.Id;

        if (string.IsNullOrWhiteSpace(model.TitreHebergement))
        {
            model.TitreHebergement = $"{typeNom} — N° {chambre.Numero}";
        }

        if (string.IsNullOrWhiteSpace(model.SousTitreHebergement))
        {
            model.SousTitreHebergement = $"Étage {chambre.Etage} · {chambre.TypeChambre?.Capacite ?? 2} hôte(s)";
        }

        var imgRaw = chambre.TypeChambre?.Images?
            .OrderByDescending(i => i.EstPrincipale)
            .FirstOrDefault()?.Chemin;

        if (string.IsNullOrWhiteSpace(model.ImagePrincipale))
        {
            model.ImagePrincipale = NormalizeImagePath(imgRaw, "/images/chambre1.jpeg");
        }
        else
        {
            model.ImagePrincipale = NormalizeImagePath(model.ImagePrincipale, "/images/chambre1.jpeg");
        }

        var prixNuit = chambre.TypeChambre?.Tarifs?.FirstOrDefault()?.PrixParNuit
                       ?? chambre.TypeChambre?.PrixBase
                       ?? 0m;

        var nuits = Math.Max(1, (model.DateDepart.Date - model.DateArrivee.Date).Days);
        if (prixNuit > 0)
        {
            model.MontantTotal = prixNuit * nuits;
        }

        return true;
    }

    private static string NormalizeImagePath(string? rawPath, string fallback)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return fallback;
        }

        var trimmed = rawPath.Trim();
        return trimmed.StartsWith("/") ? trimmed : $"/images/{trimmed}";
    }
}