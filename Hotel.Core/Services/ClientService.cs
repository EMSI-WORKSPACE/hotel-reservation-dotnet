using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class ClientService : Service<Client>, IClientService
{
    private readonly IDbContextFactory<HotelDbContext> _contextFactory;

    public ClientService(
        IDbContextFactory<HotelDbContext> contextFactory)
        : base(contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<List<Client>> SearchAsync(
        string? search,
        bool? isActive = null)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync();

        var query = db.Clients.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLower();

            query = query.Where(c =>
                c.Nom.ToLower().Contains(value) ||
                c.Prenom.ToLower().Contains(value) ||
                c.Email.ToLower().Contains(value) ||
                c.Telephone.Contains(value) ||
                c.Cin.ToLower().Contains(value));
        }

        if (isActive.HasValue)
            query = query.Where(c => c.EstActif == isActive.Value);

        return await query
            .OrderBy(c => c.Nom)
            .ThenBy(c => c.Prenom)
            .ToListAsync();
    }

    public async Task<bool> SetActiveAsync(int id, bool isActive)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync();

        var client = await db.Clients.FindAsync(id);

        if (client is null)
            return false;

        client.EstActif = isActive;

        await db.SaveChangesAsync();

        return true;
    }
}