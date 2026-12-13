using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class AlerteService(IDbContextFactory<HotelDbContext> factory)
    : Service<Alerte>(factory), IAlerteService
{
    private const int NewReservationWindowDays = 2;

    public async Task<PagedResult<Alerte>> SearchAsync(string? search, TypeAlerte? type, bool unreadOnly,
        string? sortBy, bool descending, int page, int pageSize)
    {
        await using var db = await Factory.CreateDbContextAsync();
        IQueryable<Alerte> query = db.Alertes.AsNoTracking()
            .Include(a => a.Reservation!).ThenInclude(r => r.Client);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(a => a.Message.Contains(s)
                                     || (a.Reservation != null && (a.Reservation.Reference.Contains(s)
                                                                   || a.Reservation.Client.Nom.Contains(s)
                                                                   || a.Reservation.Client.Prenom.Contains(s))));
        }

        if (type is not null) query = query.Where(a => a.Type == type);
        if (unreadOnly) query = query.Where(a => !a.EstLue);

        query = (sortBy, descending) switch
        {
            ("Type", false) => query.OrderBy(a => a.Type).ThenByDescending(a => a.DateCreation),
            ("Type", true) => query.OrderByDescending(a => a.Type).ThenByDescending(a => a.DateCreation),
            ("EstLue", false) => query.OrderBy(a => a.EstLue).ThenByDescending(a => a.DateCreation),
            ("EstLue", true) => query.OrderByDescending(a => a.EstLue).ThenByDescending(a => a.DateCreation),
            ("Reservation", false) => query.OrderBy(a => a.Reservation!.Reference).ThenByDescending(a => a.DateCreation),
            ("Reservation", true) => query.OrderByDescending(a => a.Reservation!.Reference).ThenByDescending(a => a.DateCreation),
            (_, false) => query.OrderBy(a => a.DateCreation).ThenBy(a => a.Id),
            _ => query.OrderByDescending(a => a.DateCreation).ThenByDescending(a => a.Id)
        };

        return await query.ToPagedResultAsync(page, pageSize);
    }

    public async Task<int> CountUnreadAsync()
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Alertes.CountAsync(a => !a.EstLue);
    }

    public async Task MarkAsReadAsync(int id)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var alerte = await db.Alertes.FindAsync(id);
        if (alerte is null || alerte.EstLue) return;
        alerte.EstLue = true;
        await db.SaveChangesAsync();
    }

    public async Task<int> MarkAllAsReadAsync()
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Alertes.Where(a => !a.EstLue)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.EstLue, true));
    }

    public async Task<int> GenerateAsync(DateTime today)
    {
        today = today.Date;
        var tomorrow = today.AddDays(1);
        var newSince = today.AddDays(-NewReservationWindowDays);
        var now = DateTime.Now;

        await using var db = await Factory.CreateDbContextAsync();
        var active = db.Reservations.AsNoTracking().Where(r => r.Statut != StatutReservation.Annulee);
        var created = new List<Alerte>();

        // New reservations (only recent ones, so old data does not flood the list)
        var news = await active
            .Where(r => r.DateCreation >= newSince
                        && !r.Alertes.Any(a => a.Type == TypeAlerte.NouvelleReservation))
            .Select(r => new { r.Id, r.Reference, r.DateArrivee, r.DateDepart, r.Client.Prenom, r.Client.Nom })
            .ToListAsync();
        created.AddRange(news.Select(r => New(TypeAlerte.NouvelleReservation, r.Id, now,
            $"New reservation {r.Reference} for {r.Prenom} {r.Nom} ({r.DateArrivee:dd/MM/yyyy} - {r.DateDepart:dd/MM/yyyy}).")));

        // Arrivals of the day
        var arrivals = await active
            .Where(r => r.DateArrivee >= today && r.DateArrivee < tomorrow
                        && !r.Alertes.Any(a => a.Type == TypeAlerte.ArriveeDuJour && a.DateCreation >= today))
            .Select(r => new { r.Id, r.Reference, r.NombrePersonnes, r.Client.Prenom, r.Client.Nom })
            .ToListAsync();
        created.AddRange(arrivals.Select(r => New(TypeAlerte.ArriveeDuJour, r.Id, now,
            $"Arrival today: {r.Prenom} {r.Nom}, reservation {r.Reference} ({r.NombrePersonnes} guest(s)).")));

        // Departures of the day
        var departures = await active
            .Where(r => r.DateDepart >= today && r.DateDepart < tomorrow
                        && !r.Alertes.Any(a => a.Type == TypeAlerte.DepartDuJour && a.DateCreation >= today))
            .Select(r => new { r.Id, r.Reference, r.Client.Prenom, r.Client.Nom })
            .ToListAsync();
        created.AddRange(departures.Select(r => New(TypeAlerte.DepartDuJour, r.Id, now,
            $"Departure today: {r.Prenom} {r.Nom}, reservation {r.Reference}.")));

        // Late payments: stay started (or finished) and not fully paid
        var late = await active
            .Where(r => r.DateArrivee < tomorrow
                        && r.MontantTotal > 0
                        && (r.Paiements.Where(p => p.Statut == StatutPaiement.Valide)
                            .Sum(p => (decimal?)p.Montant) ?? 0) < r.MontantTotal
                        && !r.Alertes.Any(a => a.Type == TypeAlerte.PaiementEnRetard
                                               && (!a.EstLue || a.DateCreation >= today)))
            .Select(r => new
            {
                r.Id, r.Reference, r.MontantTotal, r.Client.Prenom, r.Client.Nom,
                Paid = r.Paiements.Where(p => p.Statut == StatutPaiement.Valide).Sum(p => (decimal?)p.Montant) ?? 0
            })
            .ToListAsync();
        created.AddRange(late.Select(r => New(TypeAlerte.PaiementEnRetard, r.Id, now,
            $"Late payment: reservation {r.Reference} ({r.Prenom} {r.Nom}), {r.MontantTotal - r.Paid:N2} MAD left to pay.")));

        if (created.Count == 0) return 0;
        db.Alertes.AddRange(created);
        await db.SaveChangesAsync();
        return created.Count;
    }

    private static Alerte New(TypeAlerte type, int reservationId, DateTime now, string message) => new()
    {
        Type = type,
        ReservationId = reservationId,
        DateCreation = now,
        EstLue = false,
        Message = message
    };
}
