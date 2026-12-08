using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class TypeChambre
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Description { get; set; } = "";
    public int Capacite { get; set; }
    public decimal PrixBase { get; set; }

    public List<Chambre> Chambres { get; set; } = [];
    public List<Tarif> Tarifs { get; set; } = [];
    public List<ImageChambre> Images { get; set; } = [];
}
