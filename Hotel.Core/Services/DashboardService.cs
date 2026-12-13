using Hotel.Core.Data;
using Hotel.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

// Counts, sums and groupings run in the database. For nights, only the reservation lines that overlap
// the period are loaded (projection of 4 columns), then the nights inside the period are counted in memory.
public class DashboardService(IDbContextFactory<HotelDbContext> factory) : IDashboardService
{
    public async Task<OccupancyReport> GetOccupancyAsync(DateTime from, DateTime to)
    {
        var (start, end, days) = Period(from, to);
        await using var db = await factory.CreateDbContextAsync();

        var roomsByType = await RoomsByTypeAsync(db);
        var activeRooms = roomsByType.Sum(t => t.Rooms);
        var nights = await BookedNightsAsync(db, start, end);

        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var occupiedToday = await db.LignesReservation
            .Where(l => l.Chambre.EstActive
                        && l.Reservation.Statut != StatutReservation.Annulee
                        && l.Reservation.DateArrivee < tomorrow && l.Reservation.DateDepart > today)
            .Select(l => l.ChambreId).Distinct().CountAsync();
        var reservations = db.Reservations.Where(r => r.Statut != StatutReservation.Annulee);
        var arrivalsToday = await reservations.CountAsync(r => r.DateArrivee >= today && r.DateArrivee < tomorrow);
        var departuresToday = await reservations.CountAsync(r => r.DateDepart >= today && r.DateDepart < tomorrow);

        var perDay = nights.GroupBy(n => n.Date).ToDictionary(g => g.Key, g => g.Count());
        var perType = nights.GroupBy(n => n.Type).ToDictionary(g => g.Key, g => g.Count());

        return new OccupancyReport
        {
            From = start,
            To = end.AddDays(-1),
            ActiveRooms = activeRooms,
            OccupiedToday = occupiedToday,
            ArrivalsToday = arrivalsToday,
            DeparturesToday = departuresToday,
            NightsBooked = nights.Count,
            NightsAvailable = activeRooms * days,
            Days = Enumerable.Range(0, days)
                .Select(i => start.AddDays(i))
                .Select(d => new OccupancyDay(d, perDay.GetValueOrDefault(d), activeRooms))
                .ToList(),
            ByType = roomsByType
                .Select(t => new OccupancyByType(t.Type, t.Rooms, perType.GetValueOrDefault(t.Type), t.Rooms * days))
                .OrderByDescending(t => t.Rate).ThenBy(t => t.Type)
                .ToList()
        };
    }

    public async Task<RevenueReport> GetRevenueAsync(DateTime from, DateTime to)
    {
        var (start, end, days) = Period(from, to);
        await using var db = await factory.CreateDbContextAsync();

        var payments = db.Paiements.Where(p => p.DatePaiement >= start && p.DatePaiement < end);

        var byStatus = await payments
            .GroupBy(p => p.Statut)
            .Select(g => new { Statut = g.Key, Amount = g.Sum(p => p.Montant) })
            .ToListAsync();
        decimal Sum(StatutPaiement s) => byStatus.Where(x => x.Statut == s).Sum(x => x.Amount);

        var byMonth = await payments
            .Where(p => p.Statut == StatutPaiement.Valide || p.Statut == StatutPaiement.Rembourse)
            .GroupBy(p => new { p.DatePaiement.Year, p.DatePaiement.Month, p.Statut })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Statut, Amount = g.Sum(p => p.Montant) })
            .ToListAsync();

        var byMode = await payments
            .Where(p => p.Statut == StatutPaiement.Valide)
            .GroupBy(p => p.Mode)
            .Select(g => new { Mode = g.Key, Count = g.Count(), Amount = g.Sum(p => p.Montant) })
            .ToListAsync();

        var roomsByType = await RoomsByTypeAsync(db);
        var nights = await BookedNightsAsync(db, start, end);

        // Reservations of the period not fully paid
        var unpaid = await db.Reservations
            .Where(r => r.Statut != StatutReservation.Annulee
                        && r.DateArrivee >= start && r.DateArrivee < end)
            .Select(r => new
            {
                r.MontantTotal,
                Paid = r.Paiements.Where(p => p.Statut == StatutPaiement.Valide).Sum(p => (decimal?)p.Montant) ?? 0
            })
            .Where(x => x.Paid < x.MontantTotal)
            .ToListAsync();

        var months = new List<RevenueByMonth>();
        for (var m = new DateTime(start.Year, start.Month, 1); m < end; m = m.AddMonths(1))
        {
            var month = m;
            months.Add(new RevenueByMonth(month.Year, month.Month,
                byMonth.Where(x => x.Year == month.Year && x.Month == month.Month && x.Statut == StatutPaiement.Valide)
                    .Sum(x => x.Amount),
                byMonth.Where(x => x.Year == month.Year && x.Month == month.Month && x.Statut == StatutPaiement.Rembourse)
                    .Sum(x => x.Amount)));
        }

        return new RevenueReport
        {
            From = start,
            To = end.AddDays(-1),
            Collected = Sum(StatutPaiement.Valide),
            Pending = Sum(StatutPaiement.EnAttente),
            Refunded = Sum(StatutPaiement.Rembourse),
            ByMonth = months,
            ByMode = Enum.GetValues<ModePaiement>()
                .Select(mode => byMode.FirstOrDefault(x => x.Mode == mode) is { } x
                    ? new RevenueByMode(mode, x.Count, x.Amount)
                    : new RevenueByMode(mode, 0, 0))
                .ToList(),
            RoomRevenue = nights.Sum(n => n.Price),
            NightsBooked = nights.Count,
            NightsAvailable = roomsByType.Sum(t => t.Rooms) * days,
            ByType = nights.GroupBy(n => n.Type)
                .Select(g => new RevenueByType(g.Key, g.Count(), g.Sum(n => n.Price)))
                .OrderByDescending(t => t.Amount)
                .ToList(),
            Outstanding = unpaid.Sum(x => x.MontantTotal - x.Paid),
            UnpaidReservations = unpaid.Count
        };
    }

    // [start, end[ with end = to + 1 day
    private static (DateTime Start, DateTime End, int Days) Period(DateTime from, DateTime to)
    {
        var start = from.Date;
        var end = to.Date.AddDays(1);
        var days = (end - start).Days;
        if (days < 1) throw new ArgumentException("The end date must be on or after the start date.");
        if (days > DashboardLimits.MaxPeriodDays)
            throw new ArgumentException($"The period cannot be longer than {DashboardLimits.MaxPeriodDays} days.");
        return (start, end, days);
    }

    private static async Task<List<(string Type, int Rooms)>> RoomsByTypeAsync(HotelDbContext db)
    {
        var rows = await db.Chambres
            .Where(c => c.EstActive)
            .GroupBy(c => c.TypeChambre.Nom)
            .Select(g => new { Type = g.Key, Rooms = g.Count() })
            .ToListAsync();
        return rows.Select(r => (r.Type, r.Rooms)).ToList();
    }

    // One entry per (active room, night) booked inside [start, end[. A room counted once per night,
    // even if two reservations overlap by mistake.
    private static async Task<List<BookedNight>> BookedNightsAsync(HotelDbContext db, DateTime start, DateTime end)
    {
        var lines = await db.LignesReservation
            .Where(l => l.Chambre.EstActive
                        && l.Reservation.Statut != StatutReservation.Annulee
                        && l.Reservation.DateArrivee < end && l.Reservation.DateDepart > start)
            .Select(l => new
            {
                l.ChambreId,
                Type = l.Chambre.TypeChambre.Nom,
                l.PrixParNuit,
                l.Reservation.DateArrivee,
                l.Reservation.DateDepart
            })
            .ToListAsync();

        var seen = new HashSet<(int, DateTime)>();
        var nights = new List<BookedNight>();
        foreach (var l in lines)
        {
            var first = l.DateArrivee.Date < start ? start : l.DateArrivee.Date;
            var last = l.DateDepart.Date > end ? end : l.DateDepart.Date;
            for (var d = first; d < last; d = d.AddDays(1))
                if (seen.Add((l.ChambreId, d)))
                    nights.Add(new BookedNight(d, l.Type, l.PrixParNuit));
        }

        return nights;
    }

    private sealed record BookedNight(DateTime Date, string Type, decimal Price);
}
