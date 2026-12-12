
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public sealed class ReservationService : IReservationService
{
    private readonly IDbContextFactory<HotelDbContext> _contextFactory;

    public ReservationService(
        IDbContextFactory<HotelDbContext> contextFactory)
    {
        _contextFactory = contextFactory
            ?? throw new ArgumentNullException(nameof(contextFactory));
    }

    // -------------------------------------------------------
    // GET RESERVATIONS
    // -------------------------------------------------------

    public async Task<List<Reservation>> GetReservationsAsync(
        string? search = null,
        StatutReservation? status = null,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        IQueryable<Reservation> query = db.Reservations
            .AsNoTracking()
            .Include(r => r.Client)
            .Include(r => r.Employe)
            .Include(r => r.Lignes)
                .ThenInclude(l => l.Chambre)
                    .ThenInclude(c => c.TypeChambre)
            .Include(r => r.Paiements);

        if (status.HasValue)
        {
            query = query.Where(r => r.Statut == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();

            query = query.Where(r =>
                r.Reference.Contains(term) ||

                r.Client.Nom.Contains(term) ||
                r.Client.Prenom.Contains(term) ||
                r.Client.Email.Contains(term) ||
                r.Client.Telephone.Contains(term) ||
                r.Client.Cin.Contains(term));
        }

        return await query
            .OrderByDescending(r => r.DateCreation)
            .ToListAsync(cancellationToken);
    }

    // -------------------------------------------------------
    // GET RESERVATION DETAILS
    // -------------------------------------------------------

    public async Task<Reservation?> GetWithDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await db.Reservations
            .AsNoTracking()
            .Include(r => r.Client)
            .Include(r => r.Employe)
            .Include(r => r.Lignes)
                .ThenInclude(l => l.Chambre)
                    .ThenInclude(c => c.TypeChambre)
            .Include(r => r.Paiements)
            .FirstOrDefaultAsync(
                r => r.Id == id,
                cancellationToken);
    }

    // -------------------------------------------------------
    // GET RESERVATIONS BY CLIENT
    // -------------------------------------------------------

    public async Task<List<Reservation>> GetByClientAsync(
        int clientId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await db.Reservations
            .AsNoTracking()
            .Where(r => r.ClientId == clientId)
            .Include(r => r.Client)
            .Include(r => r.Lignes)
                .ThenInclude(l => l.Chambre)
                    .ThenInclude(c => c.TypeChambre)
            .Include(r => r.Paiements)
            .OrderByDescending(r => r.DateCreation)
            .ToListAsync(cancellationToken);
    }

    // -------------------------------------------------------
    // GET ACTIVE CLIENTS
    // -------------------------------------------------------

    public async Task<List<Client>> GetClientsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await db.Clients
            .AsNoTracking()
            .Where(c => c.EstActif)
            .OrderBy(c => c.Nom)
            .ThenBy(c => c.Prenom)
            .ToListAsync(cancellationToken);
    }

    // -------------------------------------------------------
    // GET AVAILABLE ROOMS
    // -------------------------------------------------------

    public async Task<List<Chambre>> GetAvailableRoomsAsync(
        DateTime arrival,
        DateTime departure,
        CancellationToken cancellationToken = default)
    {
        ValidateDates(arrival, departure);

        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await GetAvailableRoomsQuery(
                db,
                arrival,
                departure)
            .ToListAsync(cancellationToken);
    }

    private static IQueryable<Chambre> GetAvailableRoomsQuery(
        HotelDbContext db,
        DateTime arrival,
        DateTime departure)
    {
        return db.Chambres
            .AsNoTracking()
            .Include(c => c.TypeChambre)
            .Where(c => c.EstActive)

            // Exclude rooms blocked during the requested period.
            .Where(c => !c.Indisponibilites.Any(i =>
                i.DateDebut < departure.Date &&
                i.DateFin > arrival.Date))

            // Exclude rooms already reserved.
            .Where(c => !c.LignesReservation.Any(l =>
                l.Reservation.Statut != StatutReservation.Annulee &&
                l.Reservation.DateArrivee < departure.Date &&
                l.Reservation.DateDepart > arrival.Date))

            .OrderBy(c => c.Numero);
    }

    private static void ValidateDates(
        DateTime arrival,
        DateTime departure)
    {
        if (departure.Date <= arrival.Date)
        {
            throw new InvalidOperationException(
                "La date de départ doit être après la date d'arrivée.");
        }
    }

    // -------------------------------------------------------
    // CREATE RESERVATION
    // -------------------------------------------------------

    public async Task<Reservation> CreateAsync(
        int clientId,
        IEnumerable<int> roomIds,
        DateTime arrival,
        DateTime departure,
        int guests,
        CancellationToken cancellationToken = default)
    {
        ValidateDates(arrival, departure);

        if (arrival.Date < DateTime.Today)
        {
            throw new InvalidOperationException(
                "La date d'arrivée ne peut pas être dans le passé.");
        }

        if (guests < 1)
        {
            throw new InvalidOperationException(
                "Le nombre de personnes doit être supérieur à zéro.");
        }

        var selectedRoomIds = roomIds
            .Distinct()
            .ToList();

        if (selectedRoomIds.Count == 0)
        {
            throw new InvalidOperationException(
                "Sélectionnez au moins une chambre.");
        }

        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        bool clientExists = await db.Clients.AnyAsync(
            c => c.Id == clientId && c.EstActif,
            cancellationToken);

        if (!clientExists)
        {
            throw new InvalidOperationException(
                "Client introuvable ou inactif.");
        }

        // Recheck availability immediately before creation.
        var availableRooms = await GetAvailableRoomsQuery(
                db,
                arrival,
                departure)
            .Where(r => selectedRoomIds.Contains(r.Id))
            .ToListAsync(cancellationToken);

        if (availableRooms.Count != selectedRoomIds.Count)
        {
            throw new InvalidOperationException(
                "Une ou plusieurs chambres ne sont plus disponibles. Actualisez la liste.");
        }

        int totalCapacity = availableRooms.Sum(
            r => r.TypeChambre.Capacite);

        if (totalCapacity < guests)
        {
            throw new InvalidOperationException(
                "La capacité totale des chambres sélectionnées est insuffisante.");
        }

        var reservation = new Reservation
        {
            Reference =
                $"RES-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",

            DateCreation = DateTime.Now,
            DateArrivee = arrival.Date,
            DateDepart = departure.Date,
            NombrePersonnes = guests,
            ClientId = clientId,
            Statut = StatutReservation.EnAttente,

            Lignes = availableRooms.Select(room =>
                new LigneReservation
                {
                    ChambreId = room.Id,
                    PrixParNuit = room.TypeChambre.PrixBase
                }).ToList()
        };

        reservation.CalculerTotal();

        await db.Reservations.AddAsync(
            reservation,
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return reservation;
    }

    // -------------------------------------------------------
    // CONFIRM RESERVATION
    // -------------------------------------------------------

    public async Task ConfirmAsync(
        int reservationId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        var reservation = await db.Reservations
            .Include(r => r.Lignes)
            .FirstOrDefaultAsync(
                r => r.Id == reservationId,
                cancellationToken);

        if (reservation is null)
        {
            throw new InvalidOperationException(
                "Réservation introuvable.");
        }

        if (reservation.Statut != StatutReservation.EnAttente)
        {
            throw new InvalidOperationException(
                "Seule une réservation en attente peut être confirmée.");
        }

        var roomIds = reservation.Lignes
            .Select(l => l.ChambreId)
            .ToList();

        if (roomIds.Count == 0)
        {
            throw new InvalidOperationException(
                "Cette réservation ne contient aucune chambre.");
        }

        bool hasConflict = await db.LignesReservation.AnyAsync(l =>
            roomIds.Contains(l.ChambreId) &&
            l.ReservationId != reservationId &&
            l.Reservation.Statut != StatutReservation.Annulee &&
            l.Reservation.DateArrivee < reservation.DateDepart &&
            l.Reservation.DateDepart > reservation.DateArrivee,
            cancellationToken);

        bool hasBlockedRoom = await db.Indisponibilites.AnyAsync(i =>
            roomIds.Contains(i.ChambreId) &&
            i.DateDebut < reservation.DateDepart &&
            i.DateFin > reservation.DateArrivee,
            cancellationToken);

        if (hasConflict || hasBlockedRoom)
        {
            throw new InvalidOperationException(
                "Impossible de confirmer : une chambre n'est plus disponible.");
        }

        reservation.Confirmer();

        await db.SaveChangesAsync(cancellationToken);
    }

    // -------------------------------------------------------
    // CANCEL RESERVATION
    // -------------------------------------------------------

    public async Task CancelAsync(
        int reservationId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        var reservation = await db.Reservations
            .FirstOrDefaultAsync(
                r => r.Id == reservationId,
                cancellationToken);

        if (reservation is null)
        {
            throw new InvalidOperationException(
                "Réservation introuvable.");
        }

        reservation.Annuler();

        await db.SaveChangesAsync(cancellationToken);
    }
}
