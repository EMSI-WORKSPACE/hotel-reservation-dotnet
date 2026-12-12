using Hotel.Core.Models;

namespace Hotel.Core.Services;

public interface IChambreService : IService<Chambre>
{
    Task<List<Chambre>> GetDisponiblesAsync(DateTime arrivee, DateTime depart);

    // Admin list. search: matches Numero or type name. typeId / active: optional filters.
    // sortBy: "Numero", "Etage", "Type", "Prix", "EstActive" (default "Numero"). Items include TypeChambre.
    Task<PagedResult<Chambre>> SearchAsync(string? search, int? typeId, bool? active,
        string? sortBy, bool descending, int page, int pageSize);

    Task<bool> NumeroExistsAsync(string numero, int excludeId = 0);

    // Validate (Numero required and unique, Etage >= 0, existing type) then insert / update.
    // Throws ArgumentException with a readable message.
    Task<int> CreateAsync(Chambre chambre); // returns the new Id
    Task SaveAsync(Chambre chambre);

    // True if any reservation line (even cancelled) uses the room
    Task<bool> HasReservationsAsync(int chambreId);

    Task SetActiveAsync(int chambreId, bool active);

    // Throws InvalidOperationException if the room has reservations (deactivate it instead).
    Task DeleteIfUnusedAsync(int chambreId);
}
