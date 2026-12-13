namespace Hotel.Core.Enums;

public enum RoleEmploye
{
    Administrateur,
    Receptionniste
}

public enum StatutReservation
{
    EnAttente,
    Confirmee,
    EnCours,
    Terminee,
    Annulee
    
}

public enum ModePaiement
{
    Especes,
    Carte,
    Virement
}

public enum StatutPaiement
{
    EnAttente,
    Valide,
    Rembourse
}

public enum TypeAlerte
{
    NouvelleReservation,
    ArriveeDuJour,
    DepartDuJour,
    PaiementEnRetard
}

public enum StatutEmail
{
    EnAttente,
    Envoye,
    Echec
}