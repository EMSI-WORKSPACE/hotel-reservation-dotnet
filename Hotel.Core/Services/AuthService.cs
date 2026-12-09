using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class AuthService(IDbContextFactory<HotelDbContext> factory) : IAuthService
{
    public async Task<Employe?> LoginAsync(string email, string password)
    {
        await using var db = await factory.CreateDbContextAsync();
        var emp = await db.Employes.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Email == email.Trim());

        if (emp is null || !emp.EstActif || emp.MotDePasseHash is null) return null;
        return PasswordHasher.Verify(password, emp.MotDePasseHash) ? emp : null;
    }

    public async Task EnsureDefaultAdminAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await db.Employes.AnyAsync()) return;

        db.Employes.Add(new Employe
        {
            Nom = "Admin", Prenom = "Admin",
            Email = "admin@hotel.com", Telephone = "0000000000",
            Matricule = "EMP001", Role = RoleEmploye.Administrateur,
            DateEmbauche = DateTime.Today,
            MotDePasseHash = PasswordHasher.Hash("Admin123!")
        });
        await db.SaveChangesAsync();
    }
}