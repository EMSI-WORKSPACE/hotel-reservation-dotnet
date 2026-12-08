using Hotel.Core.Data;
using Hotel.Core.Models;
using Hotel.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class ChambreService(IDbContextFactory<HotelDbContext> factory)
    : Service<Chambre>(factory), IChambreService
{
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
}
