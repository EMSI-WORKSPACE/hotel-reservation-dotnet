using System.Globalization;
using Hotel.Core.Enums;

namespace Hotel.Client.Infrastructure;

// Formatting shared by the views
public static class Display
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public const string DefaultRoomImage = "~/images/chambreaccueil.png";

    public static string Mad(decimal amount) => amount.ToString("N2", Fr) + " MAD";

    public static string Date(DateTime date) => date.ToString("dd/MM/yyyy", Fr);

    public static string LongDate(DateTime date) => date.ToString("dddd d MMMM yyyy", Fr);

    // ImageChambre.Chemin is relative to wwwroot ("uploads/rooms/x.jpg")
    public static string ImageUrl(string? chemin) =>
        string.IsNullOrWhiteSpace(chemin) ? DefaultRoomImage : "~/" + chemin.TrimStart('/', '~');

    public static string Status(StatutReservation statut) => statut switch
    {
        StatutReservation.EnAttente => "En attente",
        StatutReservation.Confirmee => "Confirmée",
        StatutReservation.EnCours => "En cours",
        StatutReservation.Terminee => "Terminée",
        StatutReservation.Annulee => "Annulée",
        _ => statut.ToString()
    };

    public static string StatusClass(StatutReservation statut) => statut switch
    {
        StatutReservation.EnAttente => "text-bg-warning",
        StatutReservation.Confirmee => "text-bg-success",
        StatutReservation.EnCours => "text-bg-primary",
        StatutReservation.Terminee => "text-bg-secondary",
        StatutReservation.Annulee => "text-bg-danger",
        _ => "text-bg-light"
    };

    public static string Nights(int nights) => nights <= 1 ? $"{nights} nuit" : $"{nights} nuits";
}
