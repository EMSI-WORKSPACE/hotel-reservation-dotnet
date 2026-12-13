using Hotel.Core.Enums;


namespace Hotel.Core.Models;

public class Client : Utilisateur
{
    public string Cin { get; set; } = "";
    public string Adresse { get; set; } = "";
    public string Nationalite { get; set; } = "";

    public List<Reservation> Reservations { get; set; } = [];
}
