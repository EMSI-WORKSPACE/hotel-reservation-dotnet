using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class ChambreService(IDbContextFactory<HotelDbContext> factory)
    : Service<Chambre>(factory), IChambreService
{
    private const int NumeroMaxLength = 20; // HasMaxLength(20) in HotelDbContext

    public async Task<List<Chambre>> GetDisponiblesAsync(DateTime arrivee, DateTime depart)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Chambres.AsNoTracking()
            .Include(c => c.TypeChambre)
            .Where(c => c.EstActive
                        && !c.Indisponibilites.Any(i => i.DateDebut < depart && i.DateFin > arrivee)
                        && !c.LignesReservation.Any(l =>
                            l.Reservation.Statut != StatutReservation.Annulee
                            && l.Reservation.DateArrivee < depart
                            && l.Reservation.DateDepart > arrivee))
            .ToListAsync();
    }

    public async Task<PagedResult<Chambre>> SearchAsync(string? search, int? typeId, bool? active,
        string? sortBy, bool descending, int page, int pageSize)
    {
        await using var db = await Factory.CreateDbContextAsync();
        IQueryable<Chambre> query = db.Chambres.AsNoTracking().Include(c => c.TypeChambre);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(c => c.Numero.Contains(s) || c.TypeChambre.Nom.Contains(s));
        }

        if (typeId is not null) query = query.Where(c => c.TypeChambreId == typeId);
        if (active is not null) query = query.Where(c => c.EstActive == active);

        query = (sortBy, descending) switch
        {
            ("Etage", false) => query.OrderBy(c => c.Etage).ThenBy(c => c.Numero),
            ("Etage", true) => query.OrderByDescending(c => c.Etage).ThenBy(c => c.Numero),
            ("Type", false) => query.OrderBy(c => c.TypeChambre.Nom).ThenBy(c => c.Numero),
            ("Type", true) => query.OrderByDescending(c => c.TypeChambre.Nom).ThenBy(c => c.Numero),
            ("Prix", false) => query.OrderBy(c => c.TypeChambre.PrixBase).ThenBy(c => c.Numero),
            ("Prix", true) => query.OrderByDescending(c => c.TypeChambre.PrixBase).ThenBy(c => c.Numero),
            ("EstActive", false) => query.OrderBy(c => c.EstActive).ThenBy(c => c.Numero),
            ("EstActive", true) => query.OrderByDescending(c => c.EstActive).ThenBy(c => c.Numero),
            (_, true) => query.OrderByDescending(c => c.Numero),
            _ => query.OrderBy(c => c.Numero)
        };

        return await query.ToPagedResultAsync(page, pageSize);
    }

    public async Task<bool> NumeroExistsAsync(string numero, int excludeId = 0)
    {
        var n = (numero ?? "").Trim();
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Chambres.AnyAsync(c => c.Numero == n && c.Id != excludeId);
    }

    public async Task<int> CreateAsync(Chambre chambre)
    {
        await ValidateAsync(chambre);
        await using var db = await Factory.CreateDbContextAsync();
        // Only the foreign key: never insert/update the TypeChambre navigation
        var created = new Chambre
        {
            Numero = chambre.Numero.Trim(),
            Etage = chambre.Etage,
            EstActive = chambre.EstActive,
            TypeChambreId = chambre.TypeChambreId
        };
        db.Chambres.Add(created);
        await db.SaveChangesAsync();
        return created.Id;
    }

    public async Task SaveAsync(Chambre chambre)
    {
        await ValidateAsync(chambre);
        await using var db = await Factory.CreateDbContextAsync();
        var existing = await db.Chambres.FindAsync(chambre.Id)
                       ?? throw new InvalidOperationException("This room no longer exists.");
        existing.Numero = chambre.Numero.Trim();
        existing.Etage = chambre.Etage;
        existing.EstActive = chambre.EstActive;
        existing.TypeChambreId = chambre.TypeChambreId;
        await db.SaveChangesAsync();
    }

    public async Task<bool> HasReservationsAsync(int chambreId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.LignesReservation.AnyAsync(l => l.ChambreId == chambreId);
    }

    public async Task SetActiveAsync(int chambreId, bool active)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var chambre = await db.Chambres.FindAsync(chambreId)
                      ?? throw new InvalidOperationException("This room no longer exists.");
        chambre.EstActive = active;
        await db.SaveChangesAsync();
    }

    public async Task DeleteIfUnusedAsync(int chambreId)
    {
        if (await HasReservationsAsync(chambreId))
            throw new InvalidOperationException(
                "This room has reservations and cannot be deleted. Deactivate it instead.");

        // Unavailability periods of the room are removed by cascade
        await DeleteAsync(chambreId);
    }

    private async Task ValidateAsync(Chambre chambre)
    {
        var numero = (chambre.Numero ?? "").Trim();
        if (numero.Length == 0)
            throw new ArgumentException("Room number is required.");
        if (numero.Length > NumeroMaxLength)
            throw new ArgumentException($"Room number must be at most {NumeroMaxLength} characters.");
        if (chambre.Etage < 0)
            throw new ArgumentException("Floor must be 0 or more.");
        if (chambre.TypeChambreId <= 0)
            throw new ArgumentException("Choose a room type.");

        await using var db = await Factory.CreateDbContextAsync();
        if (!await db.TypesChambre.AnyAsync(t => t.Id == chambre.TypeChambreId))
            throw new ArgumentException("The selected room type no longer exists.");
        if (await db.Chambres.AnyAsync(c => c.Numero == numero && c.Id != chambre.Id))
            throw new ArgumentException($"Room number \"{numero}\" already exists.");
    }
}