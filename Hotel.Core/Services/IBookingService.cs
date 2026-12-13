using Hotel.Core.Enums;
using Hotel.Core.Models;

namespace Hotel.Core.Services;

// Website booking: search of available rooms, quote, booking, "my reservations".
// Availability rule (same as IChambreService.GetDisponiblesAsync): active room, no unavailability and no
// reservation that is not cancelled overlapping [arrival, departure[.
// Price of a night: tariff of the room type covering that night, otherwise TypeChambre.PrixBase
// (same rule as ITarifService.GetPrixParNuitAsync). Total of a stay = sum of its nights.
public interface IBookingService
{
    // Throws BookingException when the criteria are invalid (dates, guests).
    Task<PagedResult<AvailableRoom>> SearchAvailableAsync(RoomSearch search,
        CancellationToken cancellationToken = default);

    // Room types for the filter (types having at least one active room)
    Task<List<RoomTypeOption>> GetRoomTypesAsync(CancellationToken cancellationToken = default);

    // Type with its images (main image first). null if the type does not exist.
    Task<RoomTypeDetails?> GetRoomTypeAsync(int typeId, DateTime? arrival, DateTime? departure,
        CancellationToken cancellationToken = default);

    // Price of a stay in one room, checked against the current availability. Throws BookingException.
    Task<BookingQuote> QuoteAsync(int chambreId, DateTime arrival, DateTime departure, int guests,
        CancellationToken cancellationToken = default);

    // Creates the reservation (status EnAttente, one line per room, total computed here) in a transaction
    // that locks the room row and checks availability again just before saving. Then sends the
    // confirmation e-mail (a failed e-mail never cancels the reservation). Returns the reservation Id.
    // Throws BookingException (e.g. room taken in the meantime).
    Task<int> BookAsync(int clientId, int chambreId, DateTime arrival, DateTime departure, int guests,
        CancellationToken cancellationToken = default);

    // Reservations of this client only, most recent first
    Task<PagedResult<ClientReservationItem>> GetClientReservationsAsync(int clientId, int page, int pageSize,
        CancellationToken cancellationToken = default);

    // Reservation with Client, Lignes.Chambre.TypeChambre and Paiements, or null if it does not exist
    // or belongs to another client.
    Task<Reservation?> GetClientReservationAsync(int clientId, int reservationId,
        CancellationToken cancellationToken = default);

    // Cancels a reservation of this client (EnAttente or Confirmee, arrival date not passed), then sends the
    // cancellation e-mail. Throws BookingException (NotFound = true when it is not the client's reservation).
    Task CancelClientReservationAsync(int clientId, int reservationId,
        CancellationToken cancellationToken = default);
}

public static class BookingRules
{
    public const int MaxNights = 60;
    public const int MaxGuests = 20;

    public static bool CanCancel(StatutReservation statut, DateTime arrival) =>
        statut is StatutReservation.EnAttente or StatutReservation.Confirmee && arrival.Date >= DateTime.Today;
}

public sealed class RoomSearch
{
    public DateTime Arrival { get; set; }
    public DateTime Departure { get; set; }
    public int Guests { get; set; } = 1;
    public int? TypeId { get; set; }
    public decimal? MaxPricePerNight { get; set; }
    public int? MinCapacity { get; set; }

    // "price" (default), "price_desc", "capacity", "capacity_desc"
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 9;
}

public sealed record AvailableRoom(
    int ChambreId,
    string Numero,
    int Etage,
    int TypeId,
    string TypeNom,
    string Description,
    int Capacite,
    string? ImagePath,
    int Nights,
    decimal PricePerNight,
    decimal Total);

public sealed record RoomTypeOption(int Id, string Nom);

public sealed record RoomTypeDetails(
    int Id,
    string Nom,
    string Description,
    int Capacite,
    decimal PrixBase,
    decimal? PricePerNight,
    int ActiveRooms,
    List<string> Images);

public sealed record BookingQuote(
    int ChambreId,
    string Numero,
    int Etage,
    int TypeId,
    string TypeNom,
    int Capacite,
    string? ImagePath,
    DateTime Arrival,
    DateTime Departure,
    int Guests,
    int Nights,
    decimal PricePerNight,
    decimal Total);

public sealed record ClientReservationItem(
    int Id,
    string Reference,
    DateTime DateCreation,
    DateTime DateArrivee,
    DateTime DateDepart,
    int NombrePersonnes,
    StatutReservation Statut,
    decimal MontantTotal,
    decimal Paid,
    string Rooms)
{
    public int Nights => (DateDepart.Date - DateArrivee.Date).Days;
    public decimal ResteAPayer => Math.Max(0, MontantTotal - Paid);
    public bool CanCancel => BookingRules.CanCancel(Statut, DateArrivee);
}

public sealed class BookingException(string message, bool notFound = false) : Exception(message)
{
    public bool NotFound { get; } = notFound;
}
