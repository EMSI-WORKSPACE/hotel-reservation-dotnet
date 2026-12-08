using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class Alerte
{
    public int Id { get; set; }
    public TypeAlerte Type { get; set; }
    public string Message { get; set; } = "";
    public DateTime DateCreation { get; set; } = DateTime.Now;
    public bool EstLue { get; set; }

    public int? ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
}
