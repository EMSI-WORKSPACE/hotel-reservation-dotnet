using System.Data;
using System.Globalization;
using System.Net;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hotel.Core.Services;

public sealed class BookingService(
    IDbContextFactory<HotelDbContext> factory,
    IEmailService emails,
    IHotelEmailService hotelEmails,
    ILogger<BookingService> logger) : IBookingService
{
    // ===== Search =====

    public async Task<PagedResult<AvailableRoom>> SearchAvailableAsync(RoomSearch search,
        CancellationToken cancellationToken = default)
    {
        var (arrival, departure) = ValidateStay(search.Arrival, search.Departure, search.Guests);
        if (search.MaxPricePerNight is < 0) throw new BookingException("Le prix maximum doit être positif.");

        var minCapacity = Math.Max(search.Guests, search.MinCapacity ?? 0);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = Available(db, arrival, departure).Where(c => c.TypeChambre.Capacite >= minCapacity);
        if (search.TypeId is not null) query = query.Where(c => c.TypeChambreId == search.TypeId);

        var rooms = await query
            .Select(c => new
            {
                c.Id, c.Numero, c.Etage, c.TypeChambreId,
                TypeNom = c.TypeChambre.Nom, c.TypeChambre.Description, c.TypeChambre.Capacite, c.TypeChambre.PrixBase
            })
            .ToListAsync(cancellationToken);

        var typeIds = rooms.Select(r => r.TypeChambreId).Distinct().ToList();
        var prices = await StayPricesAsync(db, typeIds, arrival, departure, cancellationToken);
        var images = await MainImagesAsync(db, typeIds, cancellationToken);
        var nights = (departure - arrival).Days;

        var results = rooms
            .Select(r =>
            {
                var total = prices[r.TypeChambreId];
                return new AvailableRoom(r.Id, r.Numero, r.Etage, r.TypeChambreId, r.TypeNom, r.Description,
                    r.Capacite, images.GetValueOrDefault(r.TypeChambreId), nights, PerNight(total, nights), total);
            })
            .Where(r => search.MaxPricePerNight is null || r.PricePerNight <= search.MaxPricePerNight);

        results = search.Sort switch
        {
            "price_desc" => results.OrderByDescending(r => r.PricePerNight).ThenBy(r => r.Numero),
            "capacity" => results.OrderBy(r => r.Capacite).ThenBy(r => r.PricePerNight).ThenBy(r => r.Numero),
            "capacity_desc" => results.OrderByDescending(r => r.Capacite).ThenBy(r => r.PricePerNight)
                .ThenBy(r => r.Numero),
            _ => results.OrderBy(r => r.PricePerNight).ThenBy(r => r.Numero)
        };

        var list = results.ToList();
        var pageSize = Math.Clamp(search.PageSize, 1, 50);
        var totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)pageSize));
        var page = Math.Clamp(search.Page, 1, totalPages);
        return new PagedResult<AvailableRoom>
        {
            Items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            TotalCount = list.Count,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<List<RoomTypeOption>> GetRoomTypesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.TypesChambre.AsNoTracking()
            .Where(t => t.Chambres.Any(c => c.EstActive))
            .OrderBy(t => t.Nom)
            .Select(t => new RoomTypeOption(t.Id, t.Nom))
            .ToListAsync(cancellationToken);
    }

    public async Task<RoomTypeDetails?> GetRoomTypeAsync(int typeId, DateTime? arrival, DateTime? departure,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var type = await db.TypesChambre.AsNoTracking()
            .Where(t => t.Id == typeId)
            .Select(t => new
            {
                t.Id, t.Nom, t.Description, t.Capacite, t.PrixBase,
                ActiveRooms = t.Chambres.Count(c => c.EstActive),
                Images = t.Images.OrderByDescending(i => i.EstPrincipale).ThenBy(i => i.Id).Select(i => i.Chemin)
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (type is null) return null;

        decimal? perNight = null;
        if (arrival is { } a && departure is { } d && d.Date > a.Date && (d.Date - a.Date).Days <= BookingRules.MaxNights)
        {
            var total = (await StayPricesAsync(db, [type.Id], a.Date, d.Date, cancellationToken))[type.Id];
            perNight = PerNight(total, (d.Date - a.Date).Days);
        }

        return new RoomTypeDetails(type.Id, type.Nom, type.Description, type.Capacite, type.PrixBase, perNight,
            type.ActiveRooms, type.Images);
    }

    // ===== Quote and booking =====

    public async Task<BookingQuote> QuoteAsync(int chambreId, DateTime arrival, DateTime departure, int guests,
        CancellationToken cancellationToken = default)
    {
        (arrival, departure) = ValidateStay(arrival, departure, guests);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await BuildQuoteAsync(db, chambreId, arrival, departure, guests, cancellationToken);
    }

    public async Task<int> BookAsync(int clientId, int chambreId, DateTime arrival, DateTime departure, int guests,
        CancellationToken cancellationToken = default)
    {
        (arrival, departure) = ValidateStay(arrival, departure, guests);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var clientOk = await db.Clients.AnyAsync(c => c.Id == clientId && c.EstActif, cancellationToken);
        if (!clientOk) throw new BookingException("Votre compte est introuvable ou désactivé.");

        int reservationId;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken))
        {
            // Lock the room row: two bookings of the same room are processed one after the other,
            // so the availability check below always sees the other booking once it is committed.
            var locked = await db.Database
                .SqlQuery<int>($"SELECT Id AS Value FROM Chambres WHERE Id = {chambreId} FOR UPDATE")
                .ToListAsync(cancellationToken);
            if (locked.Count == 0) throw new BookingException("Cette chambre n'existe pas.", notFound: true);

            // Availability, capacity and price checked again inside the transaction
            var quote = await BuildQuoteAsync(db, chambreId, arrival, departure, guests, cancellationToken);

            var reservation = new Reservation
            {
                Reference = await NewReferenceAsync(db, cancellationToken),
                DateCreation = DateTime.Now,
                DateArrivee = arrival,
                DateDepart = departure,
                NombrePersonnes = guests,
                Statut = StatutReservation.EnAttente,
                ClientId = clientId,
                Lignes = [new LigneReservation { ChambreId = chambreId, PrixParNuit = quote.PricePerNight }]
            };
            reservation.CalculerTotal(); // PrixParNuit x nights for each line
            reservation.MontantAvantRemise = reservation.MontantTotal;
            reservation.TypeRemise = DiscountKind.None;
            reservation.ValeurRemise = 0;
            reservation.MontantRemise = 0;

            db.Reservations.Add(reservation);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            reservationId = reservation.Id;
        }

        await SendBookingEmailAsync(reservationId, cancellationToken);
        return reservationId;
    }

    // ===== My reservations =====

    public async Task<PagedResult<ClientReservationItem>> GetClientReservationsAsync(int clientId, int page,
        int pageSize, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var result = await db.Reservations.AsNoTracking()
            .Where(r => r.ClientId == clientId)
            .OrderByDescending(r => r.DateCreation).ThenByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id, r.Reference, r.DateCreation, r.DateArrivee, r.DateDepart, r.NombrePersonnes, r.Statut,
                r.MontantTotal,
                Paid = r.Paiements.Where(p => p.Statut == StatutPaiement.Valide).Sum(p => (decimal?)p.Montant) ?? 0,
                Rooms = r.Lignes.Select(l => l.Chambre.TypeChambre.Nom + " n° " + l.Chambre.Numero).ToList()
            })
            .ToPagedResultAsync(page, Math.Clamp(pageSize, 1, 50));

        return new PagedResult<ClientReservationItem>
        {
            Items = result.Items.Select(r => new ClientReservationItem(r.Id, r.Reference, r.DateCreation,
                r.DateArrivee, r.DateDepart, r.NombrePersonnes, r.Statut, r.MontantTotal, r.Paid,
                string.Join(", ", r.Rooms))).ToList(),
            TotalCount = result.TotalCount,
            Page = result.Page,
            PageSize = result.PageSize
        };
    }

    public async Task<Reservation?> GetClientReservationAsync(int clientId, int reservationId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Reservations.AsNoTracking()
            .Include(r => r.Client)
            .Include(r => r.Lignes).ThenInclude(l => l.Chambre).ThenInclude(c => c.TypeChambre)
            .Include(r => r.Paiements)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.ClientId == clientId, cancellationToken);
    }

    public async Task CancelClientReservationAsync(int clientId, int reservationId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var reservation = await db.Reservations
                              .FirstOrDefaultAsync(r => r.Id == reservationId && r.ClientId == clientId,
                                  cancellationToken)
                          ?? throw new BookingException("Réservation introuvable.", notFound: true);

        if (!BookingRules.CanCancel(reservation.Statut, reservation.DateArrivee))
            throw new BookingException(reservation.Statut == StatutReservation.Annulee
                ? "Cette réservation est déjà annulée."
                : "Cette réservation ne peut plus être annulée (séjour commencé ou terminé).");

        reservation.Annuler();
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await hotelEmails.SendReservationCancellationAsync(reservationId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Cancellation e-mail failed for reservation {ReservationId}", reservationId);
        }
    }

    // ===== Helpers =====

    private static (DateTime Arrival, DateTime Departure) ValidateStay(DateTime arrival, DateTime departure, int guests)
    {
        arrival = arrival.Date;
        departure = departure.Date;
        if (arrival == default || departure == default)
            throw new BookingException("Choisissez une date d'arrivée et une date de départ.");
        if (arrival < DateTime.Today)
            throw new BookingException("La date d'arrivée ne peut pas être dans le passé.");
        if (departure <= arrival)
            throw new BookingException("La date de départ doit être après la date d'arrivée.");
        if ((departure - arrival).Days > BookingRules.MaxNights)
            throw new BookingException($"Un séjour ne peut pas dépasser {BookingRules.MaxNights} nuits.");
        if (guests < 1) throw new BookingException("Le nombre de personnes doit être au moins 1.");
        if (guests > BookingRules.MaxGuests)
            throw new BookingException($"Le nombre de personnes ne peut pas dépasser {BookingRules.MaxGuests}.");
        return (arrival, departure);
    }

    private static IQueryable<Chambre> Available(HotelDbContext db, DateTime arrival, DateTime departure) =>
        db.Chambres.AsNoTracking()
            .Where(c => c.EstActive
                        && !c.Indisponibilites.Any(i => i.DateDebut < departure && i.DateFin > arrival)
                        && !c.LignesReservation.Any(l =>
                            l.Reservation.Statut != StatutReservation.Annulee
                            && l.Reservation.DateArrivee < departure
                            && l.Reservation.DateDepart > arrival));

    private static async Task<BookingQuote> BuildQuoteAsync(HotelDbContext db, int chambreId, DateTime arrival,
        DateTime departure, int guests, CancellationToken cancellationToken)
    {
        var room = await db.Chambres.AsNoTracking()
            .Where(c => c.Id == chambreId)
            .Select(c => new
            {
                c.Id, c.Numero, c.Etage, c.EstActive, c.TypeChambreId,
                TypeNom = c.TypeChambre.Nom, c.TypeChambre.Capacite
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (room is null || !room.EstActive)
            throw new BookingException("Cette chambre n'est pas proposée à la réservation.", notFound: room is null);
        if (guests > room.Capacite)
            throw new BookingException(
                $"Cette chambre accueille au maximum {room.Capacite} personne(s). Choisissez une autre chambre.");

        var free = await Available(db, arrival, departure).AnyAsync(c => c.Id == chambreId, cancellationToken);
        if (!free)
            throw new BookingException(
                "Désolé, cette chambre n'est plus disponible pour ces dates. Elle vient peut-être d'être réservée : " +
                "choisissez une autre chambre ou d'autres dates.");

        var total = (await StayPricesAsync(db, [room.TypeChambreId], arrival, departure, cancellationToken))[room.TypeChambreId];
        var nights = (departure - arrival).Days;
        var perNight = PerNight(total, nights);
        var image = (await MainImagesAsync(db, [room.TypeChambreId], cancellationToken)).GetValueOrDefault(room.TypeChambreId);

        // The reservation total is PrixParNuit x nights (Reservation.CalculerTotal), so the quote uses the same rule.
        return new BookingQuote(room.Id, room.Numero, room.Etage, room.TypeChambreId, room.TypeNom, room.Capacite,
            image, arrival, departure, guests, nights, perNight, perNight * nights);
    }

    // Average price of a night, rounded to the cent (all nights cost the same when no tariff changes)
    private static decimal PerNight(decimal total, int nights) =>
        nights <= 0 ? 0 : Math.Round(total / nights, 2, MidpointRounding.AwayFromZero);

    // Total price of the stay for each type: tariff covering the night (dates included), otherwise PrixBase
    private static async Task<Dictionary<int, decimal>> StayPricesAsync(HotelDbContext db, List<int> typeIds,
        DateTime arrival, DateTime departure, CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, decimal>();
        if (typeIds.Count == 0) return result;

        var lastNight = departure.AddDays(-1);
        var basePrices = await db.TypesChambre.AsNoTracking()
            .Where(t => typeIds.Contains(t.Id))
            .Select(t => new { t.Id, t.PrixBase })
            .ToDictionaryAsync(t => t.Id, t => t.PrixBase, cancellationToken);
        var tariffs = await db.Tarifs.AsNoTracking()
            .Where(t => typeIds.Contains(t.TypeChambreId) && t.DateDebut <= lastNight && t.DateFin >= arrival)
            .OrderBy(t => t.Id)
            .Select(t => new { t.TypeChambreId, t.DateDebut, t.DateFin, t.PrixParNuit })
            .ToListAsync(cancellationToken);

        foreach (var typeId in typeIds)
        {
            decimal total = 0;
            for (var night = arrival; night < departure; night = night.AddDays(1))
            {
                var tariff = tariffs.FirstOrDefault(t =>
                    t.TypeChambreId == typeId && t.DateDebut.Date <= night && t.DateFin.Date >= night);
                total += tariff?.PrixParNuit ?? basePrices.GetValueOrDefault(typeId);
            }

            result[typeId] = total;
        }

        return result;
    }

    // Main image of each type (EstPrincipale, otherwise the first one). Value = Chemin ("uploads/rooms/x.jpg").
    private static async Task<Dictionary<int, string>> MainImagesAsync(HotelDbContext db, List<int> typeIds,
        CancellationToken cancellationToken)
    {
        if (typeIds.Count == 0) return [];
        var images = await db.Images.AsNoTracking()
            .Where(i => typeIds.Contains(i.TypeChambreId))
            .OrderByDescending(i => i.EstPrincipale).ThenBy(i => i.Id)
            .Select(i => new { i.TypeChambreId, i.Chemin })
            .ToListAsync(cancellationToken);
        return images.GroupBy(i => i.TypeChambreId).ToDictionary(g => g.Key, g => g.First().Chemin);
    }

    private static async Task<string> NewReferenceAsync(HotelDbContext db, CancellationToken cancellationToken)
    {
        for (var i = 0; i < 5; i++)
        {
            var reference = $"RES-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
            if (!await db.Reservations.AnyAsync(r => r.Reference == reference, cancellationToken)) return reference;
        }

        throw new BookingException("Impossible de générer une référence, veuillez réessayer.");
    }

    // "Reservation registered" e-mail, logged in the Emails table. Never throws.
    private async Task SendBookingEmailAsync(int reservationId, CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var r = await db.Reservations.AsNoTracking()
                .Include(x => x.Client)
                .Include(x => x.Lignes).ThenInclude(l => l.Chambre).ThenInclude(c => c.TypeChambre)
                .FirstAsync(x => x.Id == reservationId, cancellationToken);

            var fr = CultureInfo.GetCultureInfo("fr-FR");
            var rooms = string.Join(", ", r.Lignes.Select(l =>
                $"{WebUtility.HtmlEncode(l.Chambre.TypeChambre.Nom)} n° {WebUtility.HtmlEncode(l.Chambre.Numero)}"));
            var body = $"""
                        <h2>Réservation enregistrée</h2>
                        <p>Bonjour {WebUtility.HtmlEncode($"{r.Client.Prenom} {r.Client.Nom}".Trim())},</p>
                        <p>Merci pour votre réservation. Elle est enregistrée et en attente de confirmation par l'hôtel.</p>
                        <p><b>Référence :</b> {WebUtility.HtmlEncode(r.Reference)}<br/>
                        <b>Chambre :</b> {rooms}<br/>
                        <b>Arrivée :</b> {r.DateArrivee:dd/MM/yyyy}<br/>
                        <b>Départ :</b> {r.DateDepart:dd/MM/yyyy}<br/>
                        <b>Nuits :</b> {(r.DateDepart - r.DateArrivee).Days}<br/>
                        <b>Personnes :</b> {r.NombrePersonnes}<br/>
                        <b>Total :</b> {r.MontantTotal.ToString("N2", fr)} MAD</p>
                        <p>Vous pouvez retrouver votre réservation et télécharger votre voucher dans l'espace « Mes réservations ».</p>
                        """;
            await emails.SendAsync(r.Client.Email, $"Réservation enregistrée - {r.Reference}", body, r.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Booking e-mail failed for reservation {ReservationId}", reservationId);
        }
    }
}
