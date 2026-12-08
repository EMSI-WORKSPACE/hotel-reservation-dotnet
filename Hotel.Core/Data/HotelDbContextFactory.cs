using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hotel.Core.Data;

// Used only by the "dotnet ef" commands
public class HotelDbContextFactory : IDesignTimeDbContextFactory<HotelDbContext>
{
    public HotelDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<HotelDbContext>()
            .UseMySQL(DbConfig.ConnectionString())
            .Options;
        return new HotelDbContext(options);
    }
}
