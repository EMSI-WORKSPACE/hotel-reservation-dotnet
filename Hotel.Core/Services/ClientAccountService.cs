using System.Net.Mail;
using Hotel.Core.Data;
using Microsoft.EntityFrameworkCore;

using Client = Hotel.Core.Models.Client;

namespace Hotel.Core.Services;

public sealed class ClientAccountService(IDbContextFactory<HotelDbContext> factory) : IClientAccountService
{
    public const int MinPasswordLength = 8;

    public async Task<int> RegisterAsync(ClientRegistration registration, CancellationToken cancellationToken = default)
    {
        var profile = new ClientProfile
        {
            Nom = registration.Nom,
            Prenom = registration.Prenom,
            Email = registration.Email,
            Telephone = registration.Telephone,
            Cin = registration.Cin,
            Adresse = registration.Adresse,
            Nationalite = registration.Nationalite
        };
        Normalize(profile);
        Validate(profile);
        ValidatePassword(registration.MotDePasse, nameof(ClientRegistration.MotDePasse));

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await EnsureEmailFreeAsync(db, profile.Email, 0, cancellationToken);

        var client = new Client
        {
            Nom = profile.Nom,
            Prenom = profile.Prenom,
            Email = profile.Email,
            Telephone = profile.Telephone,
            Cin = profile.Cin,
            Adresse = profile.Adresse,
            Nationalite = profile.Nationalite,
            EstActif = true,
            DateCreation = DateTime.Now,
            MotDePasseHash = PasswordHasher.Hash(registration.MotDePasse)
        };
        db.Clients.Add(client);
        await db.SaveChangesAsync(cancellationToken);
        return client.Id;
    }

    public async Task<ClientProfile?> GetProfileAsync(int clientId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Clients.AsNoTracking()
            .Where(c => c.Id == clientId && c.EstActif)
            .Select(c => new ClientProfile
            {
                Nom = c.Nom,
                Prenom = c.Prenom,
                Email = c.Email,
                Telephone = c.Telephone,
                Cin = c.Cin,
                Adresse = c.Adresse,
                Nationalite = c.Nationalite,
                DateCreation = c.DateCreation
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task UpdateProfileAsync(int clientId, ClientProfile profile, CancellationToken cancellationToken = default)
    {
        Normalize(profile);
        Validate(profile);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Id == clientId && c.EstActif, cancellationToken)
                     ?? throw new ClientAccountException("Compte introuvable ou désactivé.");
        await EnsureEmailFreeAsync(db, profile.Email, clientId, cancellationToken);

        client.Nom = profile.Nom;
        client.Prenom = profile.Prenom;
        client.Email = profile.Email;
        client.Telephone = profile.Telephone;
        client.Cin = profile.Cin;
        client.Adresse = profile.Adresse;
        client.Nationalite = profile.Nationalite;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ChangePasswordAsync(int clientId, string currentPassword, string newPassword,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Id == clientId && c.EstActif, cancellationToken)
                     ?? throw new ClientAccountException("Compte introuvable ou désactivé.");

        if (string.IsNullOrEmpty(client.MotDePasseHash) || string.IsNullOrEmpty(currentPassword) ||
            !PasswordHasher.Verify(currentPassword, client.MotDePasseHash))
            throw new ClientAccountException("Le mot de passe actuel est incorrect.", "CurrentPassword");

        ValidatePassword(newPassword, "NewPassword");
        client.MotDePasseHash = PasswordHasher.Hash(newPassword);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void Normalize(ClientProfile p)
    {
        p.Nom = (p.Nom ?? "").Trim();
        p.Prenom = (p.Prenom ?? "").Trim();
        p.Email = (p.Email ?? "").Trim().ToLowerInvariant();
        p.Telephone = (p.Telephone ?? "").Trim();
        p.Cin = (p.Cin ?? "").Trim().ToUpperInvariant();
        p.Adresse = (p.Adresse ?? "").Trim();
        p.Nationalite = (p.Nationalite ?? "").Trim();
    }

    private static void Validate(ClientProfile p)
    {
        Required(p.Nom, nameof(p.Nom), "Le nom est obligatoire.", 100);
        Required(p.Prenom, nameof(p.Prenom), "Le prénom est obligatoire.", 100);
        Required(p.Email, nameof(p.Email), "L'adresse e-mail est obligatoire.", 150);
        if (!IsEmail(p.Email))
            throw new ClientAccountException("L'adresse e-mail n'est pas valide.", nameof(p.Email));
        Required(p.Telephone, nameof(p.Telephone), "Le téléphone est obligatoire.", 30);
        if (p.Telephone.Count(char.IsDigit) < 8)
            throw new ClientAccountException("Le numéro de téléphone n'est pas valide.", nameof(p.Telephone));
        Required(p.Cin, nameof(p.Cin), "Le CIN (ou numéro de passeport) est obligatoire.", 30);
        Required(p.Adresse, nameof(p.Adresse), "L'adresse est obligatoire.", 250);
        Required(p.Nationalite, nameof(p.Nationalite), "La nationalité est obligatoire.", 80);
    }

    private static void Required(string value, string field, string message, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ClientAccountException(message, field);
        if (value.Length > max)
            throw new ClientAccountException($"Ce champ ne peut pas dépasser {max} caractères.", field);
    }

    private static bool IsEmail(string email)
    {
        try
        {
            return new MailAddress(email).Address == email && email.Contains('.');
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void ValidatePassword(string? password, string field)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            throw new ClientAccountException(
                $"Le mot de passe doit contenir au moins {MinPasswordLength} caractères.", field);
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new ClientAccountException("Le mot de passe doit contenir au moins une lettre et un chiffre.",
                field);
    }

    // E-mail unique among all accounts (clients and employees share the Utilisateurs table)
    private static async Task EnsureEmailFreeAsync(HotelDbContext db, string email, int exceptId,
        CancellationToken cancellationToken)
    {
        var used = await db.Utilisateurs.AnyAsync(u => u.Email.ToLower() == email && u.Id != exceptId,
            cancellationToken);
        if (used)
            throw new ClientAccountException("Un compte existe déjà avec cette adresse e-mail.", "Email");
    }
}
