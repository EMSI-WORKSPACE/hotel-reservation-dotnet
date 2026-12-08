using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class Indisponibilite
{
    public int Id { get; set; }
    public DateTime DateDebut { get; set; }
    public DateTime DateFin { get; set; }
    public string Motif { get; set; } = "";

    public int ChambreId { get; set; }
    public Chambre Chambre { get; set; } = null!;
}
