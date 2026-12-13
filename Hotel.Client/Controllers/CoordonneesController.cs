using System.Data;
using Hotel.Client.Models;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace Hotel.Client.Controllers;

public class CoordonneesController : Controller
{
    private readonly HotelDbContext _context;

    public CoordonneesController(HotelDbContext context)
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
        var chambre = await _context.Chambres
            .AsNoTracking()
            .Include(c => c.TypeChambre).ThenInclude(t => t.Tarifs)
            .Include(c => c.TypeChambre).ThenInclude(t => t.Images)
            .FirstOrDefaultAsync(c => c.Id == id && c.EstActive);

        if (chambre == null)
        {
            return NotFound();
        }

        var arrivee = (dateArrivee ?? DateTime.Today.AddDays(1)).Date;
        var depart = (dateDepart.HasValue && dateDepart.Value.Date > arrivee)
            ? dateDepart.Value.Date
            : arrivee.AddDays(1);

        var model = new ReservationCoordonnees
        {
            ChambreId = chambre.Id,
            NumeroChambre = chambre.Numero,
            Etage = chambre.Etage,
            NomTypeChambre = !string.IsNullOrWhiteSpace(chambre.TypeChambre?.Nom)
                ? chambre.TypeChambre!.Nom
                : (string.IsNullOrWhiteSpace(type) ? "Chambre" : type.Trim()),
            SousTitreHebergement = $"Chambre {chambre.Numero} — Étage {chambre.Etage}",
            DateArrivee = arrivee,
            DateDepart = depart,
            Adultes = Math.Clamp(adultes, 0, 5),
            Enfants = Math.Clamp(enfants, 0, 5)
        };
        model.NombrePersonnes = Math.Max(1, model.Adultes + model.Enfants);

        HydraterChambre(model, chambre);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ReservationCoordonnees model)
    {
        var chambre = await _context.Chambres
            .Include(c => c.TypeChambre).ThenInclude(t => t.Tarifs)
            .Include(c => c.TypeChambre).ThenInclude(t => t.Images)
            .Include(c => c.Indisponibilites)
            .FirstOrDefaultAsync(c => c.Id == model.ChambreId && c.EstActive);

        if (chambre == null)
        {
            return NotFound();
        }

        model.NombrePersonnes = Math.Max(1, model.Adultes + model.Enfants);
        HydraterChambre(model, chambre);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var debut = model.DateArrivee.Date;
        var fin = model.DateDepart.Date;
        if (fin <= debut)
        {
            ModelState.AddModelError(nameof(model.DateDepart), "La date de départ doit être après l'arrivée.");
            return View(model);
        }

        await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        bool indisponible = chambre.Indisponibilites
            .Any(i => i.DateDebut.Date < fin && i.DateFin.Date > debut);

        bool dejaReservee = await _context.LignesReservation
            .AnyAsync(l => l.ChambreId == chambre.Id
                && l.Reservation.Statut != StatutReservation.Annulee
                && l.Reservation.DateArrivee.Date < fin
                && l.Reservation.DateDepart.Date > debut);

        if (indisponible || dejaReservee)
        {
            ModelState.AddModelError(string.Empty, "Cette chambre n'est plus disponible sur ces dates.");
            return View(model);
        }
        var clientId = HttpContext.Session.GetInt32("ClientId") ?? 0;

        if (clientId <= 0 && !string.IsNullOrWhiteSpace(model.Email))
        {
            var emailNormalise = model.Email.Trim().ToLower();
            clientId = await _context.Utilisateurs
                .Where(u => u.Email.ToLower() == emailNormalise)
                .Select(u => u.Id)
                .FirstOrDefaultAsync();
        }

        if (clientId <= 0)
        {
            clientId = await _context.Utilisateurs
                .OrderBy(u => u.Id)
                .Select(u => u.Id)
                .FirstOrDefaultAsync();
        }

        if (clientId <= 0)
        {
            ModelState.AddModelError(string.Empty, "Aucun compte utilisateur trouvé pour associer la réservation.");
            return View(model);
        }


        var reservation = new Reservation
        {
            Reference = $"PA-{DateTime.Now.Year}-{Random.Shared.Next(1, 10000):D4}",
            DateCreation = DateTime.Now,
            DateArrivee = debut,
            DateDepart = fin,
            Adultes = model.Adultes,
            Enfants = model.Enfants,
            NombrePersonnes = model.NombrePersonnes,
            Statut = StatutReservation.Confirmee,
            TypeHebergement = model.NomTypeChambre,
            HebergementId = chambre.Id,
            TitreHebergement = $"{model.NomTypeChambre} — N° {chambre.Numero}",
            SousTitreHebergement = $"Étage {chambre.Etage} · {model.NombrePersonnes} hôte(s)",
            ImagePrincipale = model.ImagePrincipale,
            Prenom = model.Prenom,
            Nom = model.Nom,
            Email = model.Email,
            IndicatifPays = string.IsNullOrWhiteSpace(model.IndicatifPays) ? "+212" : model.IndicatifPays,
            Telephone = model.Telephone,
            Pays = model.Nationalite,
            TitulaireCarte = model.TitulaireCarte,
            NumeroCarte = model.NumeroCarte,
            DateExpiration = model.DateExpiration,
            CodeSecurite = model.CodeSecurite
        };

        if (clientId > 0)
        {
            reservation.ClientId = clientId;
        }

        int nuits = Math.Max(1, (fin - debut).Days);
        reservation.Lignes.Add(new LigneReservation
        {
            ChambreId = chambre.Id,
            PrixParNuit = model.PrixParNuit > 0 ? model.PrixParNuit : (model.MontantTotal / nuits)
        });
        reservation.CalculerTotal();

        _context.Reservations.Add(reservation);
        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["ConfirmationMessage"] =
            $"Réservation confirmée pour {reservation.TitreHebergement} ({reservation.NombreNuits} nuit(s) · {reservation.MontantTotal:N0} MAD).";

        return RedirectToAction(nameof(Confirmation), new { id = reservation.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(int id)
    {
        var reservation = await _context.Reservations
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

    private static void HydraterChambre(ReservationCoordonnees model, Chambre chambre)
    {
        model.NumeroChambre = chambre.Numero;
        model.Etage = chambre.Etage;

        if (!string.IsNullOrWhiteSpace(chambre.TypeChambre?.Nom))
        {
            model.NomTypeChambre = chambre.TypeChambre.Nom;
        }

        if (string.IsNullOrWhiteSpace(model.SousTitreHebergement))
        {
            model.SousTitreHebergement = $"Chambre {chambre.Numero} — Étage {chambre.Etage}";
        }

        var imgRaw = chambre.TypeChambre?.Images?
            .OrderByDescending(i => i.EstPrincipale)
            .FirstOrDefault()?.Chemin;

        var raw = string.IsNullOrWhiteSpace(model.ImagePrincipale) ? imgRaw : model.ImagePrincipale;
        model.ImagePrincipale = NormalizeImagePath(raw, "/images/chambre1.jpeg");

        var arrivee = model.DateArrivee == default ? DateTime.Today.AddDays(1).Date : model.DateArrivee.Date;
        var depart = (model.DateDepart == default || model.DateDepart.Date <= arrivee)
            ? arrivee.AddDays(1)
            : model.DateDepart.Date;

        model.DateArrivee = arrivee;
        model.DateDepart = depart;

        int nuits = Math.Max(1, (depart - arrivee).Days);
        decimal total = 0m;

        for (var jour = arrivee; jour < depart; jour = jour.AddDays(1))
        {
            var tarif = chambre.TypeChambre?.Tarifs?
                .Where(t => t.DateDebut.Date <= jour && t.DateFin.Date > jour)
                .OrderByDescending(t => t.DateDebut)
                .FirstOrDefault();

            total += tarif?.PrixParNuit ?? chambre.TypeChambre?.PrixBase ?? 0m;
        }

        if (total > 0)
        {
            model.PrixParNuit = Math.Round(total / nuits, 2);
            model.MontantTotal = total;
        }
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