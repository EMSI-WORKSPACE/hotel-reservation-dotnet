using System.Net.Mail;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class EmployeService(IDbContextFactory<HotelDbContext> factory) : IEmployeService
{
    private const int MinPasswordLength = 8;

    // ---------- LIST: search + filters + sort + pagination ----------
    public async Task<EmployeesPage> GetPageAsync(string? search, RoleEmploye? role, bool? active,
        string sortBy, bool descending, int page, int pageSize)
    {
        if (pageSize < 1) pageSize = 10;
        if (page < 1) page = 1;

        await using var db = await factory.CreateDbContextAsync();
        var q = db.Employes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(e => e.Nom.ToLower().Contains(s)
                             || e.Prenom.ToLower().Contains(s)
                             || e.Email.ToLower().Contains(s)
                             || e.Matricule.ToLower().Contains(s)
                             || e.Telephone.ToLower().Contains(s));
        }

        if (role.HasValue) q = q.Where(e => e.Role == role.Value);
        if (active.HasValue) q = q.Where(e => e.EstActif == active.Value);

        var ordered = sortBy switch
        {
            "Prenom" => descending ? q.OrderByDescending(e => e.Prenom) : q.OrderBy(e => e.Prenom),
            "Email" => descending ? q.OrderByDescending(e => e.Email) : q.OrderBy(e => e.Email),
            "Telephone" => descending ? q.OrderByDescending(e => e.Telephone) : q.OrderBy(e => e.Telephone),
            "Matricule" => descending ? q.OrderByDescending(e => e.Matricule) : q.OrderBy(e => e.Matricule),
            "Role" => descending ? q.OrderByDescending(e => e.Role) : q.OrderBy(e => e.Role),
            "DateEmbauche" => descending ? q.OrderByDescending(e => e.DateEmbauche) : q.OrderBy(e => e.DateEmbauche),
            "EstActif" => descending ? q.OrderByDescending(e => e.EstActif) : q.OrderBy(e => e.EstActif),
            _ => descending ? q.OrderByDescending(e => e.Nom) : q.OrderBy(e => e.Nom)
        };

        var total = await q.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var items = await ordered
            .ThenBy(e => e.Id) // stable order so pages never overlap
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new EmployeesPage(items, total, page, pageSize);
    }

    // ---------- CREATE ----------
    public async Task<Employe> CreateAsync(Employe employe, string password)
    {
        Validate(employe);
        ValidatePassword(password);

        await using var db = await factory.CreateDbContextAsync();

        var email = employe.Email.Trim();
        var emailLower = email.ToLower();
        if (await db.Employes.AnyAsync(e => e.Email.ToLower() == emailLower))
            throw new EmployeException("This e-mail address is already used.");

        var matricule = (employe.Matricule ?? "").Trim();
        if (matricule.Length == 0)
            matricule = await NextMatriculeAsync(db);
        else if (await db.Employes.AnyAsync(e => e.Matricule == matricule))
            throw new EmployeException("This employee ID already exists.");

        employe.Nom = employe.Nom.Trim();
        employe.Prenom = employe.Prenom.Trim();
        employe.Email = email;
        employe.Telephone = (employe.Telephone ?? "").Trim();
        employe.Matricule = matricule;
        employe.MotDePasseHash = PasswordHasher.Hash(password);

        db.Employes.Add(employe);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new EmployeException("Could not save: the e-mail or the employee ID may already be in use.");
        }

        return employe;
    }

    // ---------- UPDATE (employee ID and password are not changed here) ----------
    public async Task UpdateAsync(Employe employe)
    {
        Validate(employe);

        await using var db = await factory.CreateDbContextAsync();
        var emp = await db.Employes.FirstOrDefaultAsync(e => e.Id == employe.Id)
                  ?? throw new EmployeException("Employee not found.");

        var email = employe.Email.Trim();
        var emailLower = email.ToLower();
        if (await db.Employes.AnyAsync(e => e.Id != emp.Id && e.Email.ToLower() == emailLower))
            throw new EmployeException("This e-mail address is already used.");

        var losesAdminRight = emp.Role == RoleEmploye.Administrateur && emp.EstActif
                                                                     && (employe.Role != RoleEmploye.Administrateur ||
                                                                         !employe.EstActif);
        if (losesAdminRight) await EnsureAnotherAdminAsync(db, emp.Id);

        emp.Nom = employe.Nom.Trim();
        emp.Prenom = employe.Prenom.Trim();
        emp.Email = email;
        emp.Telephone = (employe.Telephone ?? "").Trim();
        emp.Role = employe.Role;
        emp.DateEmbauche = employe.DateEmbauche;
        emp.EstActif = employe.EstActif;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new EmployeException("Could not save: the e-mail may already be in use.");
        }
    }

    // ---------- ACTIVATE / DEACTIVATE ----------
    public async Task SetActiveAsync(int id, bool active)
    {
        await using var db = await factory.CreateDbContextAsync();
        var emp = await db.Employes.FirstOrDefaultAsync(e => e.Id == id)
                  ?? throw new EmployeException("Employee not found.");

        if (!active && emp.Role == RoleEmploye.Administrateur && emp.EstActif)
            await EnsureAnotherAdminAsync(db, id);

        emp.EstActif = active;
        await db.SaveChangesAsync();
    }

    // ---------- RESET PASSWORD ----------
    public async Task ResetPasswordAsync(int id, string newPassword)
    {
        ValidatePassword(newPassword);

        await using var db = await factory.CreateDbContextAsync();
        var emp = await db.Employes.FirstOrDefaultAsync(e => e.Id == id)
                  ?? throw new EmployeException("Employee not found.");

        emp.MotDePasseHash = PasswordHasher.Hash(newPassword);
        await db.SaveChangesAsync();
    }

    // ---------- DELETE ----------
    public async Task DeleteAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var emp = await db.Employes.Include(e => e.ReservationsTraitees)
                      .FirstOrDefaultAsync(e => e.Id == id)
                  ?? throw new EmployeException("Employee not found.");

        if (emp.ReservationsTraitees.Count > 0)
            throw new EmployeException(
                $"This employee handled {emp.ReservationsTraitees.Count} reservation(s) and cannot be deleted. Deactivate the account instead.");

        if (emp.Role == RoleEmploye.Administrateur && emp.EstActif)
            await EnsureAnotherAdminAsync(db, id);

        db.Employes.Remove(emp);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new EmployeException(
                "This employee is linked to other data and cannot be deleted. Deactivate the account instead.");
        }
    }

    // ---------- helpers ----------
    private static void Validate(Employe e)
    {
        if (string.IsNullOrWhiteSpace(e.Nom)) throw new EmployeException("The last name is required.");
        if (string.IsNullOrWhiteSpace(e.Prenom)) throw new EmployeException("The first name is required.");
        if (!IsValidEmail(e.Email)) throw new EmployeException("The e-mail address is not valid.");
    }

    private static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            throw new EmployeException($"The password must contain at least {MinPasswordLength} characters.");
    }

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var trimmed = email.Trim();
        try
        {
            return new MailAddress(trimmed).Address == trimmed;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // The application must always keep at least one active administrator
    private static async Task EnsureAnotherAdminAsync(HotelDbContext db, int employeId)
    {
        var other = await db.Employes.AnyAsync(e =>
            e.Id != employeId && e.Role == RoleEmploye.Administrateur && e.EstActif);
        if (!other)
            throw new EmployeException("At least one active administrator must remain.");
    }

    private static async Task<string> NextMatriculeAsync(HotelDbContext db)
    {
        var n = (await db.Employes.MaxAsync(e => (int?)e.Id) ?? 0) + 1;
        string candidate;
        do
        {
            candidate = $"EMP{n:000}";
            n++;
        } while (await db.Employes.AnyAsync(e => e.Matricule == candidate));

        return candidate;
    }
}