using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class ImageChambre
{
    public int Id { get; set; }
    public string Chemin { get; set; } = "";
    public bool EstPrincipale { get; set; }

    public int TypeChambreId { get; set; }
    public TypeChambre TypeChambre { get; set; } = null!;
}
