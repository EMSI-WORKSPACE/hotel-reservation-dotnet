using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Client.Models;

public sealed class BookingRequest
{
    public int ChambreId { get; set; }
    public DateTime Arrivee { get; set; }
    public DateTime Depart { get; set; }
    public int Personnes { get; set; } = 1;
}

public sealed class BookingSummaryViewModel
{
    public BookingRequest Request { get; set; } = new();
    public BookingQuote? Quote { get; set; }
    public string? Error { get; set; }
}

public sealed class ReservationDetailsViewModel
{
    public Reservation Reservation { get; set; } = null!;
    public string QrDataUri { get; set; } = "";
    public bool JustBooked { get; set; }

    public int Nights => (Reservation.DateDepart.Date - Reservation.DateArrivee.Date).Days;
    public decimal Paid => Reservation.Paiements.Where(p => p.Statut == Hotel.Core.Enums.StatutPaiement.Valide)
        .Sum(p => p.Montant);
    public decimal ResteAPayer => Math.Max(0, Reservation.ResteAPayer());
    public bool CanCancel => BookingRules.CanCancel(Reservation.Statut, Reservation.DateArrivee);
}

public sealed class MyReservationsViewModel
{
    public PagedResult<ClientReservationItem> Result { get; set; } = new();
}
