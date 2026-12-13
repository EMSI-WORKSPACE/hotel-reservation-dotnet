using System.Security.Cryptography;
using System.Text;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;


using Client = Hotel.Core.Models.Client;

namespace Hotel.Core.Services;


public sealed class AuthService(IDbContextFactory<HotelDbContext> factory) : IAuthService
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);

    // Existing login retained. This does not create a session, preserving old callers.
    public async Task<Employe?> LoginAsync(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return null;

        await using var db = await factory.CreateDbContextAsync();
        var normalizedEmail = email.Trim().ToLower();

        var employee = await db.Employes.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Email.ToLower() == normalizedEmail);

        if (employee is null ||
            !employee.EstActif ||
            employee.MotDePasseHash is null ||
            !PasswordHasher.Verify(password, employee.MotDePasseHash))
            return null;

        return employee;
    }

    // New administrator-only login. Non-admin employees and clients are rejected.
    public async Task<AuthenticatedSession<Employe>?> LoginAdminAsync(
        string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return null;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var employee = await db.Employes
            .FirstOrDefaultAsync(e => e.Email.ToLower() == normalizedEmail, cancellationToken);

        if (employee is null ||
            !employee.EstActif ||
            employee.Role != RoleEmploye.Administrateur ||
            string.IsNullOrWhiteSpace(employee.MotDePasseHash) ||
            !PasswordHasher.Verify(password, employee.MotDePasseHash))
            return null;

        var session = await CreateSessionAsync(db, employee.Id, "Admin", cancellationToken);
        return new AuthenticatedSession<Employe>(employee, session.RawToken, session.ExpiresAtUtc);
    }

    // New client-only login. Employee accounts cannot authenticate through this method.
    public async Task<AuthenticatedSession<Client>?> LoginClientAsync(
        string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return null;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var client = await db.Clients
            .FirstOrDefaultAsync(c => c.Email.ToLower() == normalizedEmail, cancellationToken);

        if (client is null ||
            !client.EstActif ||
            string.IsNullOrWhiteSpace(client.MotDePasseHash) ||
            !PasswordHasher.Verify(password, client.MotDePasseHash))
            return null;

        var session = await CreateSessionAsync(db, client.Id, "Client", cancellationToken);
        return new AuthenticatedSession<Client>(client, session.RawToken, session.ExpiresAtUtc);
    }

    public async Task<bool> ValidateSessionAsync(
        string sessionToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
            return false;

        var tokenHash = HashSessionToken(sessionToken);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;

        var session = await db.UserSessions
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);

        if (session is null || session.RevokedAtUtc.HasValue || session.ExpiresAtUtc <= now)
            return false;

        // Re-check account status and role on every validation.
        if (session.UserType == "Admin")
        {
            return await db.Employes.AnyAsync(
                e => e.Id == session.UserId &&
                     e.EstActif &&
                     e.Role == RoleEmploye.Administrateur,
                cancellationToken);
        }

        if (session.UserType == "Client")
        {
            return await db.Clients.AnyAsync(
                c => c.Id == session.UserId && c.EstActif,
                cancellationToken);
        }

        return false;
    }

    public async Task LogoutAsync(
        string sessionToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
            return;

        var tokenHash = HashSessionToken(sessionToken);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        var session = await db.UserSessions
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);

        if (session is null || session.RevokedAtUtc.HasValue)
            return;

        session.RevokedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task EnsureDefaultAdminAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await db.Employes.AnyAsync()) return;

        db.Employes.Add(new Employe
        {
            Nom = "Admin",
            Prenom = "Admin",
            Email = "admin@hotel.com",
            Telephone = "0000000000",
            Matricule = "EMP001",
            Role = RoleEmploye.Administrateur,
            DateEmbauche = DateTime.Today,
            MotDePasseHash = PasswordHasher.Hash("Admin123!")
        });

        await db.SaveChangesAsync();
    }

    private static async Task<(string RawToken, DateTime ExpiresAtUtc)> CreateSessionAsync(
        HotelDbContext db,
        int userId,
        string userType,
        CancellationToken cancellationToken)
    {
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var now = DateTime.UtcNow;
        var expires = now.Add(SessionLifetime);

        db.UserSessions.Add(new UserSession
        {
            UserId = userId,
            UserType = userType,
            TokenHash = HashSessionToken(rawToken),
            CreatedAtUtc = now,
            ExpiresAtUtc = expires
        });

        await db.SaveChangesAsync(cancellationToken);
        return (rawToken, expires);
    }

    private static string HashSessionToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
