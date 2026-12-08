using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class Employe : Utilisateur
{
    public string Matricule { get; set; } = "";
    public RoleEmploye Role { get; set; }
    public DateTime DateEmbauche { get; set; }

    public List<Reservation> ReservationsTraitees { get; set; } = [];
}
