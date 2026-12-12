using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class IndisponibiliteService(IDbContextFactory<HotelDbContext> factory)
    : Service<Indisponibilite>(factory), IIndisponibiliteService
{
    public async Task<PagedResult<Indisponibilite>> SearchAsync(string? search, int? chambreId, bool upcomingOnly,
        string? sortBy, bool descending, int page, int pageSize)
    {
        await using var db = await Factory.CreateDbContextAsync();
        IQueryable<Indisponibilite> query = db.Indisponibilites.AsNoTracking().Include(i => i.Chambre);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(i => i.Motif.Contains(s) || i.Chambre.Numero.Contains(s));
        }
        if (chambreId is not null) query = query.Where(i => i.ChambreId == chambreId);
        if (upcomingOnly)
        {
            var today = DateTime.Today;
            query = query.Where(i => i.DateFin > today);
        }

        query = (sortBy, descending) switch
        {
            ("DateFin", false) => query.OrderBy(i => i.DateFin),
            ("DateFin", true) => query.OrderByDescending(i => i.DateFin),
            ("Chambre", false) => query.OrderBy(i => i.Chambre.Numero).ThenBy(i => i.DateDebut),
            ("Chambre", true) => query.OrderByDescending(i => i.Chambre.Numero).ThenBy(i => i.DateDebut),
            ("Motif", false) => query.OrderBy(i => i.Motif).ThenBy(i => i.DateDebut),
            ("Motif", true) => query.OrderByDescending(i => i.Motif).ThenBy(i => i.DateDebut),
            (_, true) => query.OrderByDescending(i => i.DateDebut),
            _ => query.OrderBy(i => i.DateDebut)
        };

        return await query.ToPagedResultAsync(page, pageSize);
    }

    public async Task CreateAsync(Indisponibilite indisponibilite)
    {
        await ValidateAsync(indisponibilite);
        await using var db = await Factory.CreateDbContextAsync();
        db.Indisponibilites.Add(new Indisponibilite
        {
            ChambreId = indisponibilite.ChambreId,
            DateDebut = indisponibilite.DateDebut.Date,
            DateFin = indisponibilite.DateFin.Date,
            Motif = indisponibilite.Motif.Trim()
        });
        await db.SaveChangesAsync();
    }

    public async Task SaveAsync(Indisponibilite indisponibilite)
    {
        await ValidateAsync(indisponibilite);
        await using var db = await Factory.CreateDbContextAsync();
        var existing = await db.Indisponibilites.FindAsync(indisponibilite.Id)
                       ?? throw new InvalidOperationException("This unavailability no longer exists.");
        existing.ChambreId = indisponibilite.ChambreId;
        existing.DateDebut = indisponibilite.DateDebut.Date;
        existing.DateFin = indisponibilite.DateFin.Date;
        existing.Motif = indisponibilite.Motif.Trim();
        await db.SaveChangesAsync();
    }

    private async Task ValidateAsync(Indisponibilite indisponibilite)
    {
        if (string.IsNullOrWhiteSpace(indisponibilite.Motif))
            throw new ArgumentException("Reason is required.");
        if (indisponibilite.DateFin.Date <= indisponibilite.DateDebut.Date)
            throw new ArgumentException("End date must be after start date.");
        if (indisponibilite.ChambreId <= 0)
            throw new ArgumentException("Choose a room.");

        var debut = indisponibilite.DateDebut.Date;
        var fin = indisponibilite.DateFin.Date;
        await using var db = await Factory.CreateDbContextAsync();
        if (!await db.Chambres.AnyAsync(c => c.Id == indisponibilite.ChambreId))
            throw new ArgumentException("The selected room no longer exists.");

        // Same overlap rule as GetDisponiblesAsync. Cancelled reservations do not block rooms.
        var conflict = await db.LignesReservation.AsNoTracking()
            .Where(l => l.ChambreId == indisponibilite.ChambreId
                        && l.Reservation.Statut != StatutReservation.Annulee
                        && l.Reservation.DateArrivee < fin
                        && l.Reservation.DateDepart > debut)
            .Select(l => new { l.Reservation.Reference, l.Reservation.DateArrivee, l.Reservation.DateDepart })
            .OrderBy(r => r.DateArrivee)
            .FirstOrDefaultAsync();
        if (conflict is not null)
            throw new ArgumentException(
                $"This period overlaps reservation {conflict.Reference} " +
                $"({conflict.DateArrivee:dd/MM/yyyy} - {conflict.DateDepart:dd/MM/yyyy}). " +
                "Cancel or move the reservation first.");
    }
}
