using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class Paiement
{
    public int Id { get; set; }
    public decimal Montant { get; set; }
    public DateTime DatePaiement { get; set; } = DateTime.Now;
    public ModePaiement Mode { get; set; }
    public StatutPaiement Statut { get; set; }

    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
}
