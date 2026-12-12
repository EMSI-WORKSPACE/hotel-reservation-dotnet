using System.Data;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Client.Controllers;

public class ReservationController : Controller
{
    private readonly HotelDbContext _context;

    public ReservationController(HotelDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Rechercher(
        DateTime? dateArrivee,
        DateTime? dateDepart,
        string? categorie,
        int? capacite,
        int adultes = 2,
        int enfants = 0,
        string? optionLit = null)
    {
        var requete = _context.Chambres
            .AsNoTracking()
            .Include(c => c.TypeChambre).ThenInclude(t => t.Tarifs)
            .Include(c => c.TypeChambre).ThenInclude(t => t.Images)
            .Where(c => c.EstActive);

        if (!string.IsNullOrWhiteSpace(categorie))
            requete = requete.Where(c => c.TypeChambre.Nom.Contains(categorie));

        if (capacite.HasValue && capacite.Value > 0)
            requete = requete.Where(c => c.TypeChambre != null && c.TypeChambre.Capacite == capacite.Value);

        if (dateArrivee.HasValue && dateDepart.HasValue && dateDepart > dateArrivee)
        {
            var debut = dateArrivee.Value.Date;
            var fin = dateDepart.Value.Date;

            requete = requete.Where(c =>
                !c.Indisponibilites.Any(i => i.DateDebut < fin && i.DateFin > debut)
                && !c.LignesReservation.Any(l =>
                       l.Reservation.Statut != StatutReservation.Annulee
                    && l.Reservation.DateArrivee < fin
                    && l.Reservation.DateDepart > debut));
        }

        ViewBag.DateArrivee = dateArrivee?.ToString("yyyy-MM-dd");
        ViewBag.DateDepart = dateDepart?.ToString("yyyy-MM-dd");
        ViewBag.Categorie = categorie;
        ViewBag.Capacite = capacite;
        ViewBag.Adultes = adultes;
        ViewBag.Enfants = enfants;
        ViewBag.OptionLit = optionLit;

        return View(await requete.OrderBy(c => c.Numero).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Reserver(
        int chambreId,
        DateTime? dateArrivee,
        DateTime? dateDepart,
        int nbPersonnes = 1,
        int? adultes = null,
        int? enfants = null)
    {
        var chambre = await _context.Chambres
            .AsNoTracking()
            .Include(c => c.TypeChambre).ThenInclude(t => t.Tarifs)
            .Include(c => c.TypeChambre).ThenInclude(t => t.Images)
            .FirstOrDefaultAsync(c => c.Id == chambreId && c.EstActive);

        if (chambre == null)
            return NotFound();

        int a = adultes ?? Math.Max(1, nbPersonnes);
        int e = enfants ?? 0;

        ViewBag.DateArrivee = dateArrivee?.ToString("yyyy-MM-dd");
        ViewBag.DateDepart = dateDepart?.ToString("yyyy-MM-dd");
        ViewBag.NbPersonnes = Math.Max(1, a + e);
        ViewBag.Adultes = a;
        ViewBag.Enfants = e;

        return View(chambre);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reserver(
        int chambreId,
        DateTime dateArrivee,
        DateTime dateDepart,
        int nbPersonnes = 1,
        int? adultes = null,
        int? enfants = null)
    {
        var debut = dateArrivee.Date;
        var fin = dateDepart.Date;

        var chambre = await _context.Chambres
            .Include(c => c.TypeChambre).ThenInclude(t => t.Tarifs)
            .Include(c => c.TypeChambre).ThenInclude(t => t.Images)
            .Include(c => c.Indisponibilites)
            .FirstOrDefaultAsync(c => c.Id == chambreId && c.EstActive);

        if (chambre == null)
            return NotFound();

        int a = adultes ?? Math.Max(1, nbPersonnes);
        int e = enfants ?? 0;
        int totalPersonnes = adultes.HasValue || enfants.HasValue ? a + e : nbPersonnes;

        ViewBag.DateArrivee = debut.ToString("yyyy-MM-dd");
        ViewBag.DateDepart = fin.ToString("yyyy-MM-dd");
        ViewBag.NbPersonnes = totalPersonnes;
        ViewBag.Adultes = a;
        ViewBag.Enfants = e;

        if (debut < DateTime.Today || fin <= debut)
        {
            ModelState.AddModelError(string.Empty, "Les dates choisies ne sont pas valides.");
            return View(chambre);
        }

        if (totalPersonnes < 1 || totalPersonnes > chambre.TypeChambre.Capacite)
        {
            ModelState.AddModelError(string.Empty,
                $"La capacité maximale de cette chambre est de {chambre.TypeChambre.Capacite} personne(s).");
            return View(chambre);
        }

        var clientId = HttpContext.Session.GetInt32("ClientId");
        if (!clientId.HasValue)
            return RedirectToAction("Connexion", "Compte");

        var client = await _context.Clients
            .FirstOrDefaultAsync(cl => cl.Id == clientId.Value);

        if (client == null)
            return RedirectToAction("Connexion", "Compte");

        await using var tx = await _context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable);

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
            return View(chambre);
        }

        int nuits = (fin - debut).Days;
        decimal total = 0m;

        for (var jour = debut; jour < fin; jour = jour.AddDays(1))
        {
            var tarif = chambre.TypeChambre.Tarifs
                .Where(t => t.DateDebut.Date <= jour && t.DateFin.Date > jour)
                .OrderByDescending(t => t.DateDebut)
                .FirstOrDefault();

            total += tarif?.PrixParNuit ?? chambre.TypeChambre.PrixBase;
        }

        var image = chambre.TypeChambre.Images
            .OrderByDescending(i => i.EstPrincipale)
            .FirstOrDefault()?.Chemin ?? "";

        var reservation = new Reservation
        {
            Reference = $"RES-{DateTime.UtcNow:yyyyMMddHHmmss}-{chambre.Id}",
            DateCreation = DateTime.Now,
            DateArrivee = debut,
            DateDepart = fin,
            Adultes = a,
            Enfants = e,
            NombrePersonnes = totalPersonnes,
            Statut = StatutReservation.EnAttente,
            TypeHebergement = "Chambre",
            HebergementId = chambre.Id,
            TitreHebergement = chambre.TypeChambre.Nom,
            SousTitreHebergement = $"Chambre {chambre.Numero} — Étage {chambre.Etage}",
            ImagePrincipale = image
        };

        reservation.RemplirDepuisClient(client);

        reservation.Lignes.Add(new LigneReservation
        {
            ChambreId = chambre.Id,
            PrixParNuit = Math.Round(total / nuits, 2)
        });
        reservation.CalculerTotal();

        _context.Reservations.Add(reservation);
        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["SuccessMessage"] =
            $"Réservation {reservation.Reference} enregistrée ({reservation.MontantTotal} MAD).";
        return RedirectToAction(nameof(Rechercher));
    }
}