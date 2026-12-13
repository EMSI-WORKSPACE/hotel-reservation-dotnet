using Hotel.Core.Data;
using Hotel.Core.Enums;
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
        DateTime? dateArrivee, DateTime? dateDepart, string? categorie,
        int? capacite, int adultes = 2, int enfants = 0, string? optionLit = null)
    {
        var requete = _context.Chambres
            .AsNoTracking()
            .Include(c => c.TypeChambre).ThenInclude(t => t.Tarifs)
            .Include(c => c.TypeChambre).ThenInclude(t => t.Images)
            .Where(c => c.EstActive);

        if (!string.IsNullOrWhiteSpace(categorie))
            requete = requete.Where(c => c.TypeChambre.Nom.Contains(categorie));

        if (capacite.HasValue)
            requete = requete.Where(c => c.TypeChambre.Capacite >= capacite.Value);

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
}