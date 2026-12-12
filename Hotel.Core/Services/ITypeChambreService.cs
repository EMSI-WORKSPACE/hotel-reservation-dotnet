using Hotel.Core.Models;

namespace Hotel.Core.Services;

public interface ITypeChambreService : IService<TypeChambre>
{
    // search: matches Nom or Description. sortBy: "Nom", "Capacite", "PrixBase" (default "Nom").
    Task<PagedResult<TypeChambre>> SearchAsync(string? search, string? sortBy, bool descending, int page, int pageSize);

    // Validate then insert / update. Throws ArgumentException with a readable message.
    Task<int> CreateAsync(TypeChambre type); // returns the new Id
    Task SaveAsync(TypeChambre type);

    Task<int> CountRoomsAsync(int typeId);

    // Throws InvalidOperationException if the type still has rooms.
    Task DeleteIfUnusedAsync(int typeId);
}
