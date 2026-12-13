using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

using Client = Hotel.Core.Models.Client;

namespace Hotel.Core.Services;

public sealed class ReservationService : IReservationService
{
    private readonly IDbContextFactory<HotelDbContext> _contextFactory;
    private readonly IHotelEmailService? _emailService;

    public ReservationService(
        IDbContextFactory<HotelDbContext> contextFactory,
        IHotelEmailService? emailService = null)
    {
        _contextFactory = contextFactory
            ?? throw new ArgumentNullException(nameof(contextFactory));
        _emailService = emailService;
    }

    // GET RESERVATIONS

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
            query = query.Where(r => r.Statut == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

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

    // GET RESERVATION DETAILS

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
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    // GET RESERVATIONS BY CLIENT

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

    // GET ACTIVE CLIENTS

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

    // GET AVAILABLE ROOMS

    public async Task<List<Chambre>> GetAvailableRoomsAsync(
        DateTime arrival,
        DateTime departure,
        CancellationToken cancellationToken = default,
        int? excludeReservationId = null)
    {
        ValidateDates(arrival, departure);

        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await GetAvailableRoomsQuery(
                db,
                arrival,
                departure,
                excludeReservationId)
            .ToListAsync(cancellationToken);
    }

    // CREATE RESERVATION

    public async Task<Reservation> CreateAsync(
        int clientId,
        IEnumerable<int> roomIds,
        DateTime arrival,
        DateTime departure,
        int guests,
        CancellationToken cancellationToken = default)
    {
        ValidateReservationInput(arrival, departure, guests);

        var selectedRoomIds = roomIds.Distinct().ToList();

        if (selectedRoomIds.Count == 0)
            throw new InvalidOperationException(
                "Sélectionnez au moins une chambre.");

        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        var clientExists = await db.Clients.AnyAsync(
            c => c.Id == clientId && c.EstActif,
            cancellationToken);

        if (!clientExists)
            throw new InvalidOperationException(
                "Client introuvable ou inactif.");

        var availableRooms = await GetAvailableRoomsQuery(
                db,
                arrival,
                departure)
            .Where(r => selectedRoomIds.Contains(r.Id))
            .ToListAsync(cancellationToken);

        if (availableRooms.Count != selectedRoomIds.Count)
            throw new InvalidOperationException(
                "Une ou plusieurs chambres ne sont plus disponibles.");

        ValidateCapacity(availableRooms, guests);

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

    // UPDATE RESERVATION

    public async Task UpdateAsync(
        int reservationId,
        int clientId,
        IEnumerable<int> roomIds,
        DateTime arrival,
        DateTime departure,
        int guests,
        CancellationToken cancellationToken = default)
    {
        ValidateReservationInput(arrival, departure, guests);

        var selectedRoomIds = roomIds.Distinct().ToList();

        if (selectedRoomIds.Count == 0)
            throw new InvalidOperationException(
                "Sélectionnez au moins une chambre.");

        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        var reservation = await db.Reservations
            .Include(r => r.Lignes)
            .Include(r => r.Paiements)
            .FirstOrDefaultAsync(
                r => r.Id == reservationId,
                cancellationToken);

        if (reservation is null)
            throw new InvalidOperationException(
                "Réservation introuvable.");

        if (reservation.Statut is
            StatutReservation.Annulee or
            StatutReservation.Terminee)
        {
            throw new InvalidOperationException(
                "Cette réservation ne peut plus être modifiée.");
        }

        var clientExists = await db.Clients.AnyAsync(
            c => c.Id == clientId && c.EstActif,
            cancellationToken);

        if (!clientExists)
            throw new InvalidOperationException(
                "Client introuvable ou inactif.");

        // Check room availability, excluding this reservation itself.
        var availableRooms = await GetAvailableRoomsQuery(
                db,
                arrival,
                departure,
                reservationId)
            .Where(r => selectedRoomIds.Contains(r.Id))
            .ToListAsync(cancellationToken);

        if (availableRooms.Count != selectedRoomIds.Count)
            throw new InvalidOperationException(
                "Une ou plusieurs chambres ne sont plus disponibles.");

        ValidateCapacity(availableRooms, guests);

        // Preserve the same pricing rule as CreateAsync.
        var nights = (decimal)(departure.Date - arrival.Date).TotalDays;

        var newTotal = availableRooms.Sum(
            room => room.TypeChambre.PrixBase * nights);

        var alreadyPaid = reservation.Paiements?
            .Where(p => p.Statut == StatutPaiement.Valide)
            .Sum(p => p.Montant) ?? 0m;

        if (newTotal < alreadyPaid)
            throw new InvalidOperationException(
                "Le nouveau montant est inférieur aux paiements déjà enregistrés.");

        reservation.ClientId = clientId;
        reservation.DateArrivee = arrival.Date;
        reservation.DateDepart = departure.Date;
        reservation.NombrePersonnes = guests;

        // Remove old reservation lines.
        db.LignesReservation.RemoveRange(reservation.Lignes);
        reservation.Lignes.Clear();

        // Add updated room lines.
        foreach (var room in availableRooms)
        {
            reservation.Lignes.Add(new LigneReservation
            {
                ReservationId = reservation.Id,
                ChambreId = room.Id,
                PrixParNuit = room.TypeChambre.PrixBase
            });
        }

        reservation.CalculerTotal();

        await db.SaveChangesAsync(cancellationToken);
    }

    // CONFIRM RESERVATION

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
            throw new InvalidOperationException(
                "Réservation introuvable.");

        if (reservation.Statut != StatutReservation.EnAttente)
            throw new InvalidOperationException(
                "Seule une réservation en attente peut être confirmée.");

        var roomIds = reservation.Lignes
            .Select(l => l.ChambreId)
            .ToList();

        if (roomIds.Count == 0)
            throw new InvalidOperationException(
                "Cette réservation ne contient aucune chambre.");

        var hasConflict = await db.LignesReservation.AnyAsync(l =>
                roomIds.Contains(l.ChambreId) &&
                l.ReservationId != reservationId &&
                l.Reservation.Statut != StatutReservation.Annulee &&
                l.Reservation.DateArrivee < reservation.DateDepart &&
                l.Reservation.DateDepart > reservation.DateArrivee,
            cancellationToken);

        var hasBlockedRoom = await db.Indisponibilites.AnyAsync(i =>
                roomIds.Contains(i.ChambreId) &&
                i.DateDebut < reservation.DateDepart &&
                i.DateFin > reservation.DateArrivee,
            cancellationToken);

        if (hasConflict || hasBlockedRoom)
            throw new InvalidOperationException(
                "Impossible de confirmer : une chambre n'est plus disponible.");

        reservation.Confirmer();

        await db.SaveChangesAsync(cancellationToken);

        // Notification is deliberately best-effort: SMTP failure must not undo confirmation.
        if (_emailService is not null)
            await _emailService.SendReservationConfirmationAsync(reservationId, cancellationToken);
    }

    // CANCEL RESERVATION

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
            throw new InvalidOperationException(
                "Réservation introuvable.");

        reservation.Annuler();

        await db.SaveChangesAsync(cancellationToken);

        // Notification is deliberately best-effort: SMTP failure must not undo cancellation.
        if (_emailService is not null)
            await _emailService.SendReservationCancellationAsync(reservationId, cancellationToken);
    }

    // AVAILABILITY QUERY

    private static IQueryable<Chambre> GetAvailableRoomsQuery(
        HotelDbContext db,
        DateTime arrival,
        DateTime departure,
        int? excludeReservationId = null)
    {
        return db.Chambres
            .AsNoTracking()
            .Include(c => c.TypeChambre)
            .Where(c => c.EstActive)

            .Where(c => !c.Indisponibilites.Any(i =>
                i.DateDebut < departure.Date &&
                i.DateFin > arrival.Date))

            .Where(c => !c.LignesReservation.Any(l =>
                (!excludeReservationId.HasValue ||
                 l.ReservationId != excludeReservationId.Value) &&
                l.Reservation.Statut != StatutReservation.Annulee &&
                l.Reservation.DateArrivee < departure.Date &&
                l.Reservation.DateDepart > arrival.Date))

            .OrderBy(c => c.Numero);
    }

    // VALIDATION

    private static void ValidateReservationInput(
        DateTime arrival,
        DateTime departure,
        int guests)
    {
        ValidateDates(arrival, departure);

        if (arrival.Date < DateTime.Today)
            throw new InvalidOperationException(
                "La date d'arrivée ne peut pas être dans le passé.");

        if (guests < 1)
            throw new InvalidOperationException(
                "Le nombre de personnes doit être supérieur à zéro.");
    }

    private static void ValidateDates(
        DateTime arrival,
        DateTime departure)
    {
        if (departure.Date <= arrival.Date)
            throw new InvalidOperationException(
                "La date de départ doit être après la date d'arrivée.");
    }

    private static void ValidateCapacity(
        List<Chambre> rooms,
        int guests)
    {
        var capacity = rooms.Sum(r => r.TypeChambre.Capacite);

        if (capacity < guests)
            throw new InvalidOperationException(
                "La capacité totale des chambres sélectionnées est insuffisante.");
    }
}