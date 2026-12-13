using System.ComponentModel.DataAnnotations;
using Hotel.Core.Enums;

namespace Hotel.Core.Models;

public class Reservation : IValidatableObject
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public DateTime DateCreation { get; set; } = DateTime.Now;
    public DateTime DateArrivee { get; set; }
    public DateTime DateDepart { get; set; }
    public int NombrePersonnes { get; set; }
    public StatutReservation Statut { get; set; } = StatutReservation.EnAttente;
    public decimal MontantTotal { get; set; }

    // Détails séjour & hébergement issus de l'ancien flux réservation
    public int Adultes { get; set; } = 1;
    public int Enfants { get; set; } = 0;
    public string TypeHebergement { get; set; } = "Chambre";
    public int? HebergementId { get; set; }
    public string TitreHebergement { get; set; } = "";
    public string SousTitreHebergement { get; set; } = "";
    public string ImagePrincipale { get; set; } = "";

    // Coordonnées client & garantie carte issus de l'ancien flux réservation
    public string Prefixe { get; set; } = "M.";
    public string Prenom { get; set; } = "";
    public string Nom { get; set; } = "";
    public string Email { get; set; } = "";
    public string IndicatifPays { get; set; } = "+212";
    public string Telephone { get; set; } = "";
    public string Pays { get; set; } = "";
    public string TitulaireCarte { get; set; } = "";
    public string NumeroCarte { get; set; } = "";
    public string DateExpiration { get; set; } = "";
    public string CodeSecurite { get; set; } = "";

    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;

    public int? EmployeId { get; set; } // 0..1
    public Employe? Employe { get; set; }

    public List<LigneReservation> Lignes { get; set; } = [];
    public List<Paiement> Paiements { get; set; } = [];
    public List<Alerte> Alertes { get; set; } = [];
    public List<EmailNotification> Emails { get; set; } = [];

    public int NombreNuits => Math.Max(0, (DateDepart.Date - DateArrivee.Date).Days);

    public string NumeroCarteMasque
    {
        get
        {
            var digits = new string((NumeroCarte ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length < 4) return "";
            return $"•••• •••• •••• {digits[^4..]}";
        }
    }

    public void SynchroniserNombrePersonnes()
    {
        if (Adultes > 0 || Enfants > 0)
            NombrePersonnes = Adultes + Enfants;
    }

    public void RemplirDepuisClient(Client client)
    {
        ArgumentNullException.ThrowIfNull(client);
        ClientId = client.Id;
        Client = client;
        Nom = client.Nom;
        Prenom = client.Prenom;
        Email = client.Email;
        Telephone = client.Telephone;
        Pays = client.Nationalite;
    }

    // Requires Lignes to be loaded (Include)
    public decimal CalculerTotal()
    {
        var nuits = NombreNuits;
        MontantTotal = nuits > 0 ? Lignes.Sum(l => l.PrixParNuit * nuits) : 0m;
        return MontantTotal;
    }

    public void Confirmer()
    {
        if (Statut != StatutReservation.EnAttente)
            throw new InvalidOperationException("Seule une réservation en attente peut être confirmée.");
        Statut = StatutReservation.Confirmee;
    }

    public void Annuler()
    {
        if (Statut is StatutReservation.Terminee or StatutReservation.Annulee)
            throw new InvalidOperationException("Cette réservation ne peut plus être annulée.");
        Statut = StatutReservation.Annulee;
    }

    // Requires Paiements to be loaded (Include)
    public decimal ResteAPayer() =>
        MontantTotal - Paiements.Where(p => p.Statut == StatutPaiement.Valide).Sum(p => p.Montant);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DateDepart.Date <= DateArrivee.Date)
        {
            yield return new ValidationResult(
                "La date de départ doit être après la date d'arrivée.",
                [nameof(DateDepart)]);
        }

        if (NombrePersonnes <= 0 && (Adultes + Enfants) <= 0)
        {
            yield return new ValidationResult(
                "Le nombre de personnes doit être supérieur à zéro.",
                [nameof(NombrePersonnes)]);
        }
    }

    /*public decimal ResteAPayer()
    {
        return MontantTotal - Paiements.Where(p => p.Statut == StatutPaiement.Valide).Sum(p => p.Montant);
    }*/
}