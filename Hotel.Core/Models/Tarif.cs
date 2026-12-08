using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class Tarif
{
    public int Id { get; set; }
    public string Libelle { get; set; } = "";
    public DateTime DateDebut { get; set; }
    public DateTime DateFin { get; set; }
    public decimal PrixParNuit { get; set; }

    public int TypeChambreId { get; set; }
    public TypeChambre TypeChambre { get; set; } = null!;
}
