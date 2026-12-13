using Hotel.Core.Enums;
using Hotel.Core.Services;

namespace Hotel.Core.Models;

public class Reservation
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public DateTime DateCreation { get; set; } = DateTime.Now;
    public DateTime DateArrivee { get; set; }
    public DateTime DateDepart { get; set; }
    public int NombrePersonnes { get; set; }
    public StatutReservation Statut { get; set; } = StatutReservation.EnAttente;

    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;

    public int? EmployeId { get; set; } // 0..1
    public Employe? Employe { get; set; }

    public List<LigneReservation> Lignes { get; set; } = [];
    public List<Paiement> Paiements { get; set; } = [];
    public List<Alerte> Alertes { get; set; } = [];
    public List<EmailNotification> Emails { get; set; } = [];
    
    // Pricing before discount
    public decimal MontantAvantRemise { get; set; }

// Commercial discount
    public DiscountKind TypeRemise { get; set; } = DiscountKind.None;

    public decimal ValeurRemise { get; set; }

    public decimal MontantRemise { get; set; }

// Final amount after discount
    public decimal MontantTotal { get; set; }

    // Requires Lignes to be loaded (Include)
    public decimal CalculerTotal()
    {
        var nuits = (DateDepart.Date - DateArrivee.Date).Days;
        MontantTotal = Lignes.Sum(l => l.PrixParNuit * nuits);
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
    public decimal ResteAPayer()
    {
        return MontantTotal - Paiements.Where(p => p.Statut == StatutPaiement.Valide).Sum(p => p.Montant);
    }
}