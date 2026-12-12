using Hotel.Core.Models;

namespace Hotel.Core.Services;

// Periods when a room cannot be booked (works, maintenance...).
// Same rule as reservations and IChambreService.GetDisponiblesAsync: the room is blocked from DateDebut
// and available again on DateFin (like a check-out day).
public interface IIndisponibiliteService : IService<Indisponibilite>
{
    // search: Motif or room number. chambreId: optional filter. upcomingOnly: periods not finished yet.
    // sortBy: "DateDebut", "DateFin", "Chambre", "Motif" (default "DateDebut"). Items include Chambre.
    Task<PagedResult<Indisponibilite>> SearchAsync(string? search, int? chambreId, bool upcomingOnly,
        string? sortBy, bool descending, int page, int pageSize);

    // Validate (Motif required, DateFin > DateDebut, existing room, no overlap with a reservation
    // that is not cancelled) then insert / update. Throws ArgumentException with a readable message.
    Task CreateAsync(Indisponibilite indisponibilite);
    Task SaveAsync(Indisponibilite indisponibilite);
}
