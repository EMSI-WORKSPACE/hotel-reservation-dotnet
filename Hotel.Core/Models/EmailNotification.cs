using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class EmailNotification
{
    public int Id { get; set; }
    public string Destinataire { get; set; } = "";
    public string Sujet { get; set; } = "";
    public string Corps { get; set; } = "";
    public StatutEmail Statut { get; set; } = StatutEmail.EnAttente;
    public DateTime? DateEnvoi { get; set; }

    public int? ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
}
