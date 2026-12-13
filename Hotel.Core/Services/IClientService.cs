using Hotel.Core.Models;

using Client = Hotel.Core.Models.Client;

namespace Hotel.Core.Services;

// One row of the admin clients list (with the number of reservations, computed in the database)
public record ClientListItem(
    int Id,
    string Nom,
    string Prenom,
    string Email,
    string Telephone,
    string Cin,
    string Nationalite,
    bool EstActif,
    DateTime DateCreation,
    int NbReservations)
{
    public string NomComplet => $"{Prenom} {Nom}".Trim();
}

public interface IClientService : IService<Client>
{
    // search: Nom, Prenom, Email, Telephone or Cin. active / nationalite: optional filters.
    // sortBy: "Nom", "Email", "Nationalite", "DateCreation", "EstActif", "NbReservations" (default "Nom").
    Task<PagedResult<ClientListItem>> SearchAsync(string? search, bool? active, string? nationalite,
        string? sortBy, bool descending, int page, int pageSize);

    // Distinct non-empty nationalities, for the filter
    Task<List<string>> GetNationalitesAsync();

    Task<bool> HasReservationsAsync(int clientId);

    Task SetActiveAsync(int clientId, bool active);

    // Throws InvalidOperationException if the client has reservations (deactivate instead).
    Task DeleteIfUnusedAsync(int clientId);
}