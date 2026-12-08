using Hotel.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

// A new DbContext per operation: safe for both web and desktop
public class Service<T>(IDbContextFactory<HotelDbContext> factory) : IService<T> where T : class
{
    protected readonly IDbContextFactory<HotelDbContext> Factory = factory;

    public async Task<T?> GetByIdAsync(int id)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Set<T>().FindAsync(id);
    }

    public async Task<List<T>> GetAllAsync()
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Set<T>().AsNoTracking().ToListAsync();
    }

    public async Task AddAsync(T entity)
    {
        await using var db = await Factory.CreateDbContextAsync();
        db.Set<T>().Add(entity);
        await db.SaveChangesAsync();
    }

    public async Task UpdateAsync(T entity)
    {
        await using var db = await Factory.CreateDbContextAsync();
        db.Set<T>().Update(entity);
        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var entity = await db.Set<T>().FindAsync(id);
        if (entity is null) return;
        db.Set<T>().Remove(entity);
        await db.SaveChangesAsync();
    }
}
