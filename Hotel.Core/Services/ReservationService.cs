using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class ReservationService(IDbContextFactory<HotelDbContext> factory)
    : Service<Reservation>(factory), IReservationService
{
    public async Task<Reservation?> GetWithDetailsAsync(int id)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Reservations
            .Include(r => r.Client)
            .Include(r => r.Lignes).ThenInclude(l => l.Chambre)
            .Include(r => r.Paiements)
            .FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<List<Reservation>> GetByClientAsync(int clientId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Reservations.AsNoTracking()
            .Where(r => r.ClientId == clientId)
            .OrderByDescending(r => r.DateArrivee)
            .ToListAsync();
    }
}
