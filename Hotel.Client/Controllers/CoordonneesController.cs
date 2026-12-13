using Hotel.Client.Models;
using Hotel.Core.Data;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace Hotel.Client.Controllers;

public class CoordonneesController : Controller
{
    private readonly HotelDbContext _context;
    private readonly IReservationService _reservations;

    public CoordonneesController(HotelDbContext context, IReservationService reservations)
    {
        _context = context;
        _reservations = reservations;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int id, DateTime? dateArrivee,
        DateTime? dateDepart, int adultes = 2, int enfants = 0)
    {
        var arrivee = (dateArrivee ?? DateTime.Today.AddDays(1)).Date;
        var model = new ReservationCoordonnees
        {
            ChambreId = id,
            DateArrivee = arrivee,
            DateDepart = dateDepart?.Date > arrivee ? dateDepart.Value.Date : arrivee.AddDays(1),
            Adultes = Math.Clamp(adultes, 0, 5),
            Enfants = Math.Clamp(enfants, 0, 5)
        };

        return await RemplirAsync(model) ? View(model) : NotFound();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ReservationCoordonnees model)
    {
        var clientId = HttpContext.Session.GetInt32("ClientId");
        if (clientId is null) return RedirectToAction("Connexion", "Compte");

        if (!await RemplirAsync(model)) return NotFound();
        if (!ModelState.IsValid) return View(model);

        try
        {
            var reservation = await _reservations.CreateAsync(
                clientId.Value, [model.ChambreId],
                model.DateArrivee, model.DateDepart, model.NombrePersonnes);

            var client = await _context.Clients.FirstOrDefaultAsync(c => c.Id == clientId.Value);
            if (client is not null)
            {
                client.Cin = model.Cin.Trim();
                client.Adresse = model.Adresse.Trim();
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Confirmation), new { id = reservation.Id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(int id)
    {
        var clientId = HttpContext.Session.GetInt32("ClientId");
        var reservation = await _context.Reservations
            .Include(r => r.Client)
            .Include(r => r.Lignes).ThenInclude(l => l.Chambre)
                .ThenInclude(c => c.TypeChambre).ThenInclude(t => t.Images)
            .FirstOrDefaultAsync(r => r.Id == id && r.ClientId == clientId);

        if (reservation is null) return RedirectToAction("Index", "Home");

        using var generateur = new QRCodeGenerator();
        var donnees = generateur.CreateQrCode(reservation.Reference, QRCodeGenerator.ECCLevel.Q);
        ViewBag.QrSvg = new SvgQRCode(donnees).GetGraphic(5, "#5b1630", "#ffffff");

        return View(reservation);
    }

    private async Task<bool> RemplirAsync(ReservationCoordonnees model)
    {
        var chambre = await _context.Chambres
            .AsNoTracking()
            .Include(c => c.TypeChambre).ThenInclude(t => t.Images)
            .FirstOrDefaultAsync(c => c.Id == model.ChambreId && c.EstActive);

        if (chambre is null) return false;

        var type = chambre.TypeChambre;
        model.NumeroChambre = chambre.Numero;
        model.Etage = chambre.Etage;
        model.NomTypeChambre = type.Nom;
        model.SousTitreHebergement = $"Chambre {chambre.Numero} · Étage {chambre.Etage}";
        model.NombrePersonnes = model.Adultes + model.Enfants;

        var image = type.Images.OrderByDescending(i => i.EstPrincipale)
            .FirstOrDefault()?.Chemin ?? "chambre1.jpeg";
        model.ImagePrincipale = image.StartsWith("/") ? image : $"/images/{image}";

        // Même prix que ReservationService : PrixBase
        model.PrixParNuit = type.PrixBase;
        model.MontantTotal = type.PrixBase * model.NombreNuits;
        return true;
    }
}