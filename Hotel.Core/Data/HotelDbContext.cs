using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Data;

public class HotelDbContext : DbContext
{
    public DbSet<Chambre> Chambres => Set<Chambre>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
        => options.UseNpgsql(DbConfig.ConnectionString());
}