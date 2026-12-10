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
        .Include(c => c.TypeChambre)
            .ThenInclude(t => t.Tarifs)
        .Include(c => c.TypeChambre)
            .ThenInclude(t => t.Images)
        .FirstOrDefaultAsync(c => c.Id == chambreId && c.EstActive);

    if (chambre == null)
    {
        return NotFound();
    }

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
        .Include(c => c.TypeChambre)
            .ThenInclude(t => t.Tarifs)
        .Include(c => c.TypeChambre)
            .ThenInclude(t => t.Images)
        .Include(c => c.Indisponibilites)
        .FirstOrDefaultAsync(c => c.Id == chambreId && c.EstActive);

    if (chambre == null)
    {
        return NotFound();
    }

    int a = adultes ?? Math.Max(1, nbPersonnes);
    int e = enfants ?? 0;
    int totalPersonnes = adultes.HasValue || enfants.HasValue ? a + e : nbPersonnes;

    ViewBag.DateArrivee = dateArrivee.ToString("yyyy-MM-dd");
    ViewBag.DateDepart = dateDepart.ToString("yyyy-MM-dd");
    ViewBag.NbPersonnes = totalPersonnes;
    ViewBag.Adultes = a;
    ViewBag.Enfants = e;

    if (fin <= debut)
    {
        ModelState.AddModelError(string.Empty, "La date de départ doit être après la date d'arrivée.");
        return View(chambre);
    }

    if (totalPersonnes < 1 || totalPersonnes > chambre.TypeChambre.Capacite)
    {
        ModelState.AddModelError(string.Empty, $"La capacité maximale de cette chambre est de {chambre.TypeChambre.Capacite} personne(s).");
        return View(chambre);
    }

    var clientId = HttpContext.Session.GetInt32("ClientId");
    if (!clientId.HasValue)
    {
        return RedirectToAction("Connexion", "Compte");
    }

    var client = await _context.Clients
        .FirstOrDefaultAsync(cl => cl.Id == clientId.Value);

    if (client == null)
    {
        return RedirectToAction("Connexion", "Compte");
    }

    await using var tx = await _context.Database.BeginTransactionAsync();

    bool indisponible = chambre.Indisponibilites.Any(ind => ind.DateDebut.Date < fin && ind.DateFin.Date > debut);

    bool dejaReservee = await _context.LignesReservation
        .AnyAsync(lr => lr.ChambreId == chambre.Id &&
            lr.Reservation.Statut != StatutReservation.Annulee &&
            lr.Reservation.DateArrivee.Date < fin &&
            lr.Reservation.DateDepart.Date > debut);

    if (indisponible || dejaReservee)
    {
        ModelState.AddModelError(string.Empty, "Cette chambre n'est plus disponible sur ces dates.");
        return View(chambre);
    }

    int nuits = (fin - debut).Days;
    decimal totalNuits = 0m;

    for (var jour = debut; jour < fin; jour = jour.AddDays(1))
    {
        var tarifJour = chambre.TypeChambre.Tarifs
            .Where(t => t.DateDebut.Date <= jour && t.DateFin.Date > jour)
            .OrderByDescending(t => t.DateDebut)
            .FirstOrDefault();

        totalNuits += tarifJour?.PrixParNuit ?? chambre.TypeChambre.PrixBase;
    }

    decimal prixParNuitMoyen = nuits > 0 ? Math.Round(totalNuits / nuits, 2) : chambre.TypeChambre.PrixBase;

    var imagePrincipale = chambre.TypeChambre.Images?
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
        ImagePrincipale = imagePrincipale
    };

    reservation.RemplirDepuisClient(client);
    reservation.SynchroniserNombrePersonnes();

    var ligne = new LigneReservation
    {
        ChambreId = chambre.Id,
        PrixParNuit = prixParNuitMoyen
    };

    reservation.Lignes.Add(ligne);
    reservation.CalculerTotal();

    _context.Reservations.Add(reservation);
    await _context.SaveChangesAsync();
    await tx.CommitAsync();

    TempData["SuccessMessage"] = $"Réservation {reservation.Reference} enregistrée ({reservation.MontantTotal} MAD).";
    return RedirectToAction(nameof(Rechercher));
}