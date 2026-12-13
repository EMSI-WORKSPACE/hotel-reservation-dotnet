using System.ComponentModel.DataAnnotations;
using Hotel.Core.Enums;

namespace Hotel.Client.Models;

public class ReservationCoordonnees
{
    public int ChambreId { get; set; }
    public string NumeroChambre { get; set; } = "";
    public int Etage { get; set; }
    public string NomTypeChambre { get; set; } = "";
    public string SousTitreHebergement { get; set; } = "";
    public string ImagePrincipale { get; set; } = "";
    public decimal PrixParNuit { get; set; }
    public decimal MontantTotal { get; set; }
    public DateTime DateArrivee { get; set; }
    public DateTime DateDepart { get; set; }
    public int NombrePersonnes { get; set; }
    public int Adultes { get; set; } = 2;
    public int Enfants { get; set; }
    public int NombreNuits => Math.Max(0, (DateDepart.Date - DateArrivee.Date).Days);

    [Required] public string Prenom { get; set; } = "";
    [Required] public string Nom { get; set; } = "";
    [Required] public string Cin { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Adresse { get; set; } = "";
    [Required] public string IndicatifPays { get; set; } = "+212";
    [Required] public string Telephone { get; set; } = "";
    [Required] public string Nationalite { get; set; } = "Maroc";

    public ModePaiement ModePaiement { get; set; }
    [Required] public string TitulaireCarte { get; set; } = "";
    [Required] public string NumeroCarte { get; set; } = "";
    [Required] public string DateExpiration { get; set; } = "";
    [Required] public string CodeSecurite { get; set; } = "";
}