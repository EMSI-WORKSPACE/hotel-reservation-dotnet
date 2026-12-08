using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class LigneReservation
{
    public int Id { get; set; }
    public decimal PrixParNuit { get; set; }

    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;

    public int ChambreId { get; set; }
    public Chambre Chambre { get; set; } = null!;
}
