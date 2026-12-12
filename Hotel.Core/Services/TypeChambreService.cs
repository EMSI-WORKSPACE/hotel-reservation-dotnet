using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class TypeChambreService(IDbContextFactory<HotelDbContext> factory)
    : Service<TypeChambre>(factory), ITypeChambreService
{
    public async Task<PagedResult<TypeChambre>> SearchAsync(
        string? search, string? sortBy, bool descending, int page, int pageSize)
    {
        await using var db = await Factory.CreateDbContextAsync();
        IQueryable<TypeChambre> query = db.TypesChambre.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(t => t.Nom.Contains(s) || t.Description.Contains(s));
        }

        query = (sortBy, descending) switch
        {
            ("Capacite", false) => query.OrderBy(t => t.Capacite).ThenBy(t => t.Nom),
            ("Capacite", true) => query.OrderByDescending(t => t.Capacite).ThenBy(t => t.Nom),
            ("PrixBase", false) => query.OrderBy(t => t.PrixBase).ThenBy(t => t.Nom),
            ("PrixBase", true) => query.OrderByDescending(t => t.PrixBase).ThenBy(t => t.Nom),
            (_, true) => query.OrderByDescending(t => t.Nom),
            _ => query.OrderBy(t => t.Nom)
        };

        return await query.ToPagedResultAsync(page, pageSize);
    }

    public async Task<int> CreateAsync(TypeChambre type)
    {
        Validate(type);
        await using var db = await Factory.CreateDbContextAsync();
        var created = new TypeChambre
        {
            Nom = type.Nom.Trim(),
            Description = type.Description?.Trim() ?? "",
            Capacite = type.Capacite,
            PrixBase = type.PrixBase
        };
        db.TypesChambre.Add(created);
        await db.SaveChangesAsync();
        return created.Id;
    }

    public async Task SaveAsync(TypeChambre type)
    {
        Validate(type);
        await using var db = await Factory.CreateDbContextAsync();
        var existing = await db.TypesChambre.FindAsync(type.Id)
                       ?? throw new InvalidOperationException("This room type no longer exists.");

        // Copy scalar fields only: never touch rooms, tariffs or images from here
        existing.Nom = type.Nom.Trim();
        existing.Description = type.Description?.Trim() ?? "";
        existing.Capacite = type.Capacite;
        existing.PrixBase = type.PrixBase;
        await db.SaveChangesAsync();
    }

    public async Task<int> CountRoomsAsync(int typeId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Chambres.CountAsync(c => c.TypeChambreId == typeId);
    }

    public async Task DeleteIfUnusedAsync(int typeId)
    {
        var rooms = await CountRoomsAsync(typeId);
        if (rooms > 0)
            throw new InvalidOperationException(
                $"This room type cannot be deleted: {rooms} room(s) still use it. " +
                "Move or delete these rooms first.");

        // Tariffs and images of the type are removed by cascade
        await DeleteAsync(typeId);
    }

    private static void Validate(TypeChambre type)
    {
        if (string.IsNullOrWhiteSpace(type.Nom))
            throw new ArgumentException("Name is required.");
        if (type.Capacite <= 0)
            throw new ArgumentException("Capacity must be greater than 0.");
        if (type.PrixBase <= 0)
            throw new ArgumentException("Base price must be greater than 0.");
    }
}
