using System.Globalization;
using Hotel.Core.Models;

namespace Hotel.Core.Services;

// Text encoded in the reservation QR code (back-office dialog, voucher PDF, website).
// Plain text so any phone scanner shows it; the first line identifies the hotel document.
public static class ReservationQr
{
    public const string Header = "HOTEL RESERVATION";

    // Needs Client and Lignes.Chambre loaded (IReservationService.GetWithDetailsAsync).
    public static string BuildPayload(Reservation r)
    {
        var nights = Math.Max(0, (r.DateDepart.Date - r.DateArrivee.Date).Days);
        var rooms = string.Join(", ", r.Lignes.Select(l => l.Chambre?.Numero).Where(n => !string.IsNullOrEmpty(n)));
        var client = r.Client is null ? "" : $"{r.Client.Prenom} {r.Client.Nom}".Trim();

        return string.Join("\n",
            Header,
            $"Ref: {r.Reference}",
            $"Client: {client}",
            $"Arrival: {r.DateArrivee:dd/MM/yyyy}",
            $"Departure: {r.DateDepart:dd/MM/yyyy}",
            $"Nights: {nights}",
            $"Guests: {r.NombrePersonnes}",
            $"Rooms: {rooms}",
            $"Total: {r.MontantTotal.ToString("0.00", CultureInfo.InvariantCulture)}",
            $"Status: {r.Statut}");
    }
}
