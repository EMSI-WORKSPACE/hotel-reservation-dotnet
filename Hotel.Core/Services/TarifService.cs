using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class TarifService(IDbContextFactory<HotelDbContext> factory)
    : Service<Tarif>(factory), ITarifService
{
    public async Task<PagedResult<Tarif>> SearchAsync(string? search, int? typeId, string? sortBy, bool descending,
        int page, int pageSize)
    {
        await using var db = await Factory.CreateDbContextAsync();
        IQueryable<Tarif> query = db.Tarifs.AsNoTracking().Include(t => t.TypeChambre);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(t => t.Libelle.Contains(s) || t.TypeChambre.Nom.Contains(s));
        }

        if (typeId is not null) query = query.Where(t => t.TypeChambreId == typeId);

        query = (sortBy, descending) switch
        {
            ("DateFin", false) => query.OrderBy(t => t.DateFin),
            ("DateFin", true) => query.OrderByDescending(t => t.DateFin),
            ("PrixParNuit", false) => query.OrderBy(t => t.PrixParNuit).ThenBy(t => t.DateDebut),
            ("PrixParNuit", true) => query.OrderByDescending(t => t.PrixParNuit).ThenBy(t => t.DateDebut),
            ("Libelle", false) => query.OrderBy(t => t.Libelle).ThenBy(t => t.DateDebut),
            ("Libelle", true) => query.OrderByDescending(t => t.Libelle).ThenBy(t => t.DateDebut),
            ("Type", false) => query.OrderBy(t => t.TypeChambre.Nom).ThenBy(t => t.DateDebut),
            ("Type", true) => query.OrderByDescending(t => t.TypeChambre.Nom).ThenBy(t => t.DateDebut),
            (_, true) => query.OrderByDescending(t => t.DateDebut),
            _ => query.OrderBy(t => t.DateDebut)
        };

        return await query.ToPagedResultAsync(page, pageSize);
    }

    public async Task CreateAsync(Tarif tarif)
    {
        await ValidateAsync(tarif);
        await using var db = await Factory.CreateDbContextAsync();
        db.Tarifs.Add(new Tarif
        {
            Libelle = tarif.Libelle.Trim(),
            DateDebut = tarif.DateDebut.Date,
            DateFin = tarif.DateFin.Date,
            PrixParNuit = tarif.PrixParNuit,
            TypeChambreId = tarif.TypeChambreId
        });
        await db.SaveChangesAsync();
    }

    public async Task SaveAsync(Tarif tarif)
    {
        await ValidateAsync(tarif);
        await using var db = await Factory.CreateDbContextAsync();
        var existing = await db.Tarifs.FindAsync(tarif.Id)
                       ?? throw new InvalidOperationException("This tariff no longer exists.");
        existing.Libelle = tarif.Libelle.Trim();
        existing.DateDebut = tarif.DateDebut.Date;
        existing.DateFin = tarif.DateFin.Date;
        existing.PrixParNuit = tarif.PrixParNuit;
        existing.TypeChambreId = tarif.TypeChambreId;
        await db.SaveChangesAsync();
    }

    public async Task<decimal> GetPrixParNuitAsync(int typeId, DateTime nuit)
    {
        var day = nuit.Date;
        await using var db = await Factory.CreateDbContextAsync();
        var tarif = await db.Tarifs.AsNoTracking()
            .Where(t => t.TypeChambreId == typeId && t.DateDebut <= day && t.DateFin >= day)
            .Select(t => (decimal?)t.PrixParNuit)
            .FirstOrDefaultAsync();
        if (tarif is not null) return tarif.Value;

        return await db.TypesChambre.Where(t => t.Id == typeId).Select(t => t.PrixBase).FirstOrDefaultAsync();
    }

    private async Task ValidateAsync(Tarif tarif)
    {
        if (string.IsNullOrWhiteSpace(tarif.Libelle))
            throw new ArgumentException("Label is required.");
        if (tarif.DateFin.Date <= tarif.DateDebut.Date)
            throw new ArgumentException("End date must be after start date.");
        if (tarif.PrixParNuit <= 0)
            throw new ArgumentException("Price per night must be greater than 0.");
        if (tarif.TypeChambreId <= 0)
            throw new ArgumentException("Choose a room type.");

        var debut = tarif.DateDebut.Date;
        var fin = tarif.DateFin.Date;
        await using var db = await Factory.CreateDbContextAsync();
        if (!await db.TypesChambre.AnyAsync(t => t.Id == tarif.TypeChambreId))
            throw new ArgumentException("The selected room type no longer exists.");

        // Both ends included: [a, b] and [c, d] overlap when a <= d and c <= b
        var overlap = await db.Tarifs.AsNoTracking()
            .Where(t => t.TypeChambreId == tarif.TypeChambreId && t.Id != tarif.Id
                                                               && t.DateDebut <= fin && debut <= t.DateFin)
            .OrderBy(t => t.DateDebut)
            .FirstOrDefaultAsync();
        if (overlap is not null)
            throw new ArgumentException(
                $"This period overlaps the tariff \"{overlap.Libelle}\" " +
                $"({overlap.DateDebut:dd/MM/yyyy} - {overlap.DateFin:dd/MM/yyyy}) of the same room type.");
    }
}