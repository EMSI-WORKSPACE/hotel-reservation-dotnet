using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

using Client = Hotel.Core.Models.Client;

namespace Hotel.Core.Services;

public class ClientService(IDbContextFactory<HotelDbContext> factory)
    : Service<Client>(factory), IClientService
{
    public async Task<PagedResult<ClientListItem>> SearchAsync(string? search, bool? active, string? nationalite,
        string? sortBy, bool descending, int page, int pageSize)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var query = db.Clients.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(c => c.Nom.Contains(s) || c.Prenom.Contains(s) || c.Email.Contains(s)
                                     || c.Telephone.Contains(s) || c.Cin.Contains(s));
        }

        if (active is not null) query = query.Where(c => c.EstActif == active);
        if (!string.IsNullOrWhiteSpace(nationalite)) query = query.Where(c => c.Nationalite == nationalite);

        query = (sortBy, descending) switch
        {
            ("Email", false) => query.OrderBy(c => c.Email),
            ("Email", true) => query.OrderByDescending(c => c.Email),
            ("Nationalite", false) => query.OrderBy(c => c.Nationalite).ThenBy(c => c.Nom),
            ("Nationalite", true) => query.OrderByDescending(c => c.Nationalite).ThenBy(c => c.Nom),
            ("DateCreation", false) => query.OrderBy(c => c.DateCreation),
            ("DateCreation", true) => query.OrderByDescending(c => c.DateCreation),
            ("EstActif", false) => query.OrderBy(c => c.EstActif).ThenBy(c => c.Nom),
            ("EstActif", true) => query.OrderByDescending(c => c.EstActif).ThenBy(c => c.Nom),
            ("NbReservations", false) => query.OrderBy(c => c.Reservations.Count).ThenBy(c => c.Nom),
            ("NbReservations", true) => query.OrderByDescending(c => c.Reservations.Count).ThenBy(c => c.Nom),
            (_, true) => query.OrderByDescending(c => c.Nom).ThenByDescending(c => c.Prenom),
            _ => query.OrderBy(c => c.Nom).ThenBy(c => c.Prenom)
        };

        return await query
            .Select(c => new ClientListItem(c.Id, c.Nom, c.Prenom, c.Email, c.Telephone, c.Cin,
                c.Nationalite, c.EstActif, c.DateCreation, c.Reservations.Count))
            .ToPagedResultAsync(page, pageSize);
    }

    public async Task<List<string>> GetNationalitesAsync()
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Clients.AsNoTracking()
            .Where(c => c.Nationalite != "")
            .Select(c => c.Nationalite).Distinct().OrderBy(n => n)
            .ToListAsync();
    }

    public async Task<bool> HasReservationsAsync(int clientId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Reservations.AnyAsync(r => r.ClientId == clientId);
    }

    public async Task SetActiveAsync(int clientId, bool active)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var client = await db.Clients.FindAsync(clientId)
                     ?? throw new InvalidOperationException("This client no longer exists.");
        client.EstActif = active;
        await db.SaveChangesAsync();
    }

    public async Task DeleteIfUnusedAsync(int clientId)
    {
        if (await HasReservationsAsync(clientId))
            throw new InvalidOperationException(
                "This client has reservations and cannot be deleted. Deactivate the account instead.");
        await DeleteAsync(clientId);
    }
}