using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class Chambre
{
    public int Id { get; set; }
    public string Numero { get; set; } = "";
    public int Etage { get; set; }
    public bool EstActive { get; set; } = true;

    public int TypeChambreId { get; set; }
    public TypeChambre TypeChambre { get; set; } = null!;

    public List<Indisponibilite> Indisponibilites { get; set; } = [];
    public List<LigneReservation> LignesReservation { get; set; } = [];
}
