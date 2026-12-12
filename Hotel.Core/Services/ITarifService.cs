using Hotel.Core.Models;

namespace Hotel.Core.Services;

// Seasonal prices of a room type. Periods are whole days, both ends included:
// a tariff from 01/07 to 31/08 applies to every night starting between those two dates.
public interface ITarifService : IService<Tarif>
{
    // search: Libelle or type name. typeId: optional filter.
    // sortBy: "DateDebut", "DateFin", "PrixParNuit", "Libelle", "Type" (default "DateDebut"). Items include TypeChambre.
    Task<PagedResult<Tarif>> SearchAsync(string? search, int? typeId, string? sortBy, bool descending,
        int page, int pageSize);

    // Validate (Libelle required, DateFin > DateDebut, PrixParNuit > 0, existing type,
    // no overlap with another tariff of the same type) then insert / update.
    // Throws ArgumentException with a readable message.
    Task CreateAsync(Tarif tarif);
    Task SaveAsync(Tarif tarif);

    // Price of one night for a room type: the tariff covering that date, otherwise TypeChambre.PrixBase.
    Task<decimal> GetPrixParNuitAsync(int typeId, DateTime nuit);
}
