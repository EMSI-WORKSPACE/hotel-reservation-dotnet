
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Hotel.Core.Services;

public class EmployeService : IEmployeService
{
    private const int MinPasswordLength = 8;
    private const int MaxResetAttempts = 5;

    private static readonly TimeSpan ResetCodeLifetime =
        TimeSpan.FromMinutes(5);

    private static readonly TimeSpan ResetRequestCooldown =
        TimeSpan.FromSeconds(60);

    private readonly IDbContextFactory<HotelDbContext> factory;
    private readonly IEmailService emailService;
    private readonly IMemoryCache memoryCache;

    public EmployeService(
        IDbContextFactory<HotelDbContext> factory,
        IEmailService emailService,
        IMemoryCache memoryCache)
    {
        this.factory = factory
            ?? throw new ArgumentNullException(nameof(factory));

        this.emailService = emailService
            ?? throw new ArgumentNullException(nameof(emailService));

        this.memoryCache = memoryCache
            ?? throw new ArgumentNullException(nameof(memoryCache));
    }

    // ============================================================
    // LIST: SEARCH + FILTERS + SORT + PAGINATION
    // ============================================================

    public async Task<EmployeesPage> GetPageAsync(
        string? search,
        RoleEmploye? role,
        bool? active,
        string sortBy,
        bool descending,
        int page,
        int pageSize)
    {
        if (pageSize < 1)
            pageSize = 10;

        if (page < 1)
            page = 1;

        await using var db = await factory.CreateDbContextAsync();

        var query = db.Employes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchTerm = search.Trim().ToLowerInvariant();

            query = query.Where(e =>
                e.Nom.ToLower().Contains(searchTerm) ||
                e.Prenom.ToLower().Contains(searchTerm) ||
                e.Email.ToLower().Contains(searchTerm) ||
                e.Matricule.ToLower().Contains(searchTerm) ||
                e.Telephone.ToLower().Contains(searchTerm));
        }

        if (role.HasValue)
            query = query.Where(e => e.Role == role.Value);

        if (active.HasValue)
            query = query.Where(e => e.EstActif == active.Value);

        var ordered = sortBy switch
        {
            "Prenom" => descending
                ? query.OrderByDescending(e => e.Prenom)
                : query.OrderBy(e => e.Prenom),

            "Email" => descending
                ? query.OrderByDescending(e => e.Email)
                : query.OrderBy(e => e.Email),

            "Telephone" => descending
                ? query.OrderByDescending(e => e.Telephone)
                : query.OrderBy(e => e.Telephone),

            "Matricule" => descending
                ? query.OrderByDescending(e => e.Matricule)
                : query.OrderBy(e => e.Matricule),

            "Role" => descending
                ? query.OrderByDescending(e => e.Role)
                : query.OrderBy(e => e.Role),

            "DateEmbauche" => descending
                ? query.OrderByDescending(e => e.DateEmbauche)
                : query.OrderBy(e => e.DateEmbauche),

            "EstActif" => descending
                ? query.OrderByDescending(e => e.EstActif)
                : query.OrderBy(e => e.EstActif),

            _ => descending
                ? query.OrderByDescending(e => e.Nom)
                : query.OrderBy(e => e.Nom)
        };

        var total = await query.CountAsync();

        var totalPages = Math.Max(
            1,
            (int)Math.Ceiling(total / (double)pageSize));

        if (page > totalPages)
            page = totalPages;

        var employees = await ordered
            .ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new EmployeesPage(
            employees,
            total,
            page,
            pageSize);
    }

    // ============================================================
    // CREATE EMPLOYEE
    // ============================================================

    public async Task<Employe> CreateAsync(
        Employe employe,
        string? password = null)
    {
        Validate(employe);

        var generatedPassword = string.IsNullOrWhiteSpace(password);

        password = generatedPassword
            ? GenerateTemporaryPassword()
            : password;

        ValidatePassword(password);

        await using var db = await factory.CreateDbContextAsync();

        var email = employe.Email.Trim();
        var normalizedEmail = email.ToLowerInvariant();

        var emailExists = await db.Employes.AnyAsync(e =>
            e.Email.ToLower() == normalizedEmail);

        if (emailExists)
            throw new EmployeException(
                "This e-mail address is already used.");

        var matricule = (employe.Matricule ?? "").Trim();

        if (matricule.Length == 0)
        {
            matricule = await NextMatriculeAsync(db);
        }
        else
        {
            var matriculeExists = await db.Employes.AnyAsync(
                e => e.Matricule == matricule);

            if (matriculeExists)
                throw new EmployeException(
                    "This employee ID already exists.");
        }

        employe.Nom = employe.Nom.Trim();
        employe.Prenom = employe.Prenom.Trim();
        employe.Email = email;
        employe.Telephone = (employe.Telephone ?? "").Trim();
        employe.Matricule = matricule;
        employe.MotDePasseHash = PasswordHasher.Hash(password!);

        db.Employes.Add(employe);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new EmployeException(
                "Could not save: the e-mail or employee ID may already be in use.");
        }

        // Send temporary password only when it was generated automatically.
        if (generatedPassword)
        {
            var firstName = WebUtility.HtmlEncode(employe.Prenom);
            var lastName = WebUtility.HtmlEncode(employe.Nom);
            var login = WebUtility.HtmlEncode(employe.Email);
            var employeeNumber = WebUtility.HtmlEncode(employe.Matricule);
            var role = WebUtility.HtmlEncode(employe.Role.ToString());
            var safePassword = WebUtility.HtmlEncode(password!);

            var html = $"""
                <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto;color:#172033">
                    <h2>Welcome to Hotel Reservation</h2>

                    <p>Hello {firstName} {lastName},</p>

                    <p>Your employee account has been created successfully.</p>

                    <div style="background:#f3f6fb;padding:18px;border-radius:8px">
                        <p><b>Login email:</b> {login}</p>
                        <p><b>Temporary password:</b> <code>{safePassword}</code></p>
                        <p><b>Employee ID:</b> {employeeNumber}</p>
                        <p><b>Role:</b> {role}</p>
                    </div>

                    <p>Please sign in and change this temporary password as soon as possible.</p>

                    <p>Hotel Reservation Team</p>
                </div>
                """;

            // The employee account remains created even if email delivery fails.
            await emailService.SendAsync(
                employe.Email,
                "Your Hotel Reservation employee account",
                html);
        }

        return employe;
    }

    // ============================================================
    // UPDATE EMPLOYEE
    // ============================================================

    public async Task UpdateAsync(Employe employe)
    {
        Validate(employe);

        await using var db = await factory.CreateDbContextAsync();

        var employee = await db.Employes
            .FirstOrDefaultAsync(e => e.Id == employe.Id)
            ?? throw new EmployeException("Employee not found.");

        var oldEmail = employee.Email.Trim();
        var newEmail = employe.Email.Trim();

        var normalizedNewEmail = newEmail.ToLowerInvariant();

        var emailAlreadyUsed = await db.Employes.AnyAsync(e =>
            e.Id != employee.Id &&
            e.Email.ToLower() == normalizedNewEmail);

        if (emailAlreadyUsed)
            throw new EmployeException(
                "This e-mail address is already used.");

        var emailChanged = !string.Equals(
            oldEmail,
            newEmail,
            StringComparison.OrdinalIgnoreCase);

        // Do not allow removing or deactivating the last active administrator.
        var losesAdminRight =
            employee.Role == RoleEmploye.Administrateur &&
            employee.EstActif &&
            (employe.Role != RoleEmploye.Administrateur ||
             !employe.EstActif);

        if (losesAdminRight)
            await EnsureAnotherAdminAsync(db, employee.Id);

        employee.Nom = employe.Nom.Trim();
        employee.Prenom = employe.Prenom.Trim();
        employee.Email = newEmail;
        employee.Telephone = (employe.Telephone ?? "").Trim();
        employee.Role = employe.Role;
        employee.DateEmbauche = employe.DateEmbauche;
        employee.EstActif = employe.EstActif;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new EmployeException(
                "Could not save: the e-mail may already be in use.");
        }

        if (!emailChanged)
            return;

        // Invalidate pending reset codes for both email addresses.
        memoryCache.Remove(GetResetCacheKey(oldEmail.ToLowerInvariant()));
        memoryCache.Remove(GetResetCacheKey(newEmail.ToLowerInvariant()));

        memoryCache.Remove(GetResetCooldownKey(oldEmail.ToLowerInvariant()));
        memoryCache.Remove(GetResetCooldownKey(newEmail.ToLowerInvariant()));

        var safeName = WebUtility.HtmlEncode(
            $"{employee.Prenom} {employee.Nom}");

        var safeNewEmail = WebUtility.HtmlEncode(newEmail);

        // Notification sent to the old address.
        var oldAddressHtml = $"""
            <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto;color:#172033">
                <h2>Security alert: employee email changed</h2>

                <p>Hello {safeName},</p>

                <p>
                    The email address associated with your
                    Hotel Reservation account has been changed.
                </p>

                <p><b>New email address:</b> {safeNewEmail}</p>

                <p>
                    If you did not authorize this change,
                    contact your hotel administrator immediately.
                </p>

                <p>Hotel Reservation Team</p>
            </div>
            """;

        // Confirmation sent to the new address.
        var newAddressHtml = $"""
            <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto;color:#172033">
                <h2>Email address updated</h2>

                <p>Hello {safeName},</p>

                <p>
                    Your Hotel Reservation account is now associated
                    with this email address:
                </p>

                <p><b>{safeNewEmail}</b></p>

                <p>Hotel Reservation Team</p>
            </div>
            """;

        await emailService.SendAsync(
            oldEmail,
            "Security alert: your employee email was changed",
            oldAddressHtml);

        await emailService.SendAsync(
            newEmail,
            "Your employee email address was updated",
            newAddressHtml);
    }

    // ============================================================
    // ACTIVATE / DEACTIVATE EMPLOYEE
    // ============================================================

    public async Task SetActiveAsync(int id, bool active)
    {
        await using var db = await factory.CreateDbContextAsync();

        var employee = await db.Employes
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new EmployeException("Employee not found.");

        if (!active &&
            employee.Role == RoleEmploye.Administrateur &&
            employee.EstActif)
        {
            await EnsureAnotherAdminAsync(db, id);
        }

        employee.EstActif = active;

        await db.SaveChangesAsync();
    }

    // ============================================================
    // ADMIN PASSWORD RESET
    // ============================================================

    public async Task ResetPasswordAsync(
        int id,
        string newPassword)
    {
        ValidatePassword(newPassword);

        await using var db = await factory.CreateDbContextAsync();

        var employee = await db.Employes
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new EmployeException("Employee not found.");

        employee.MotDePasseHash = PasswordHasher.Hash(newPassword);

        await db.SaveChangesAsync();
    }

    // ============================================================
    // REQUEST PASSWORD RESET CODE
    // ============================================================

    public async Task RequestPasswordResetAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new EmployeException("Email is required.");

        var normalizedEmail = email.Trim().ToLowerInvariant();

        var cacheKey = GetResetCacheKey(normalizedEmail);
        var cooldownKey = GetResetCooldownKey(normalizedEmail);

        // Prevent repeated requests.
        if (memoryCache.TryGetValue(cooldownKey, out _))
        {
            throw new EmployeException(
                "Please wait before requesting another verification code.");
        }

        await using var db = await factory.CreateDbContextAsync();

        var employee = await db.Employes
            .AsNoTracking()
            .FirstOrDefaultAsync(e =>
                e.Email.ToLower() == normalizedEmail);

        // Do not reveal whether an email address exists.
        if (employee == null)
            return;

        // Generate a cryptographically secure six-digit code.
        var code = RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6");

        var state = new PasswordResetState
        {
            CodeHash = HashResetCode(normalizedEmail, code),
            Attempts = 0,
            IsVerified = false
        };

        // Store only the hash, never the original OTP.
        memoryCache.Set(
            cacheKey,
            state,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ResetCodeLifetime
            });

        // Reserve the cooldown while the email is being sent.
        memoryCache.Set(
            cooldownKey,
            true,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ResetRequestCooldown
            });

        var safeName = WebUtility.HtmlEncode(employee.Prenom);
        var safeCode = WebUtility.HtmlEncode(code);

        var html = $"""
            <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto;color:#172033">
                <h2>Password reset request</h2>

                <p>Hello {safeName},</p>

                <p>
                    Use this verification code to reset your
                    Hotel Reservation password:
                </p>

                <div style="background:#f3f6fb;padding:20px;text-align:center;border-radius:8px">
                    <h1 style="letter-spacing:8px">{safeCode}</h1>
                </div>

                <p>This code expires in 5 minutes.</p>

                <p>If you did not request this, you can ignore this email.</p>

                <p>Hotel Reservation Team</p>
            </div>
            """;

        try
        {
            var notification = await emailService.SendAsync(
                employee.Email,
                "Password reset verification code",
                html);

            if (notification.Statut != StatutEmail.Envoye)
            {
                memoryCache.Remove(cacheKey);
                memoryCache.Remove(cooldownKey);

                throw new EmployeException(
                    "The verification email could not be sent. Check your SMTP configuration and try again.");
            }
        }
        catch
        {
            memoryCache.Remove(cacheKey);
            memoryCache.Remove(cooldownKey);
            throw;
        }
    }

    // ============================================================
    // VERIFY PASSWORD RESET CODE
    // ============================================================

    public Task VerifyPasswordResetCodeAsync(
        string email,
        string code)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new EmployeException("Email is required.");

        if (!IsValidResetCode(code))
        {
            throw new EmployeException(
                "Enter a valid six-digit verification code.");
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var cacheKey = GetResetCacheKey(normalizedEmail);

        if (!memoryCache.TryGetValue(
                cacheKey,
                out PasswordResetState? state) ||
            state == null)
        {
            throw new EmployeException(
                "The verification code is invalid or expired. Request a new code.");
        }

        if (state.IsVerified)
            return Task.CompletedTask;

        var submittedHash = HashResetCode(
            normalizedEmail,
            code);

        var isCorrect = CryptographicOperations.FixedTimeEquals(
            state.CodeHash,
            submittedHash);

        if (!isCorrect)
        {
            state.Attempts++;

            var remainingAttempts = MaxResetAttempts - state.Attempts;

            if (remainingAttempts <= 0)
            {
                memoryCache.Remove(cacheKey);

                throw new EmployeException(
                    "Too many incorrect attempts. Request a new code.");
            }

            throw new EmployeException(
                $"Incorrect code. {remainingAttempts} attempt(s) remaining.");
        }

        // Mark the code as verified.
        // The password fields can now be enabled by the UI.
        state.IsVerified = true;

        return Task.CompletedTask;
    }

    // ============================================================
    // CHANGE PASSWORD AFTER CODE VERIFICATION
    // ============================================================

    public async Task VerifyResetCodeAndChangePasswordAsync(
        string email,
        string code,
        string newPassword)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new EmployeException("Email is required.");

        if (!IsValidResetCode(code))
        {
            throw new EmployeException(
                "Enter a valid six-digit verification code.");
        }

        ValidatePassword(newPassword);

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var cacheKey = GetResetCacheKey(normalizedEmail);

        if (!memoryCache.TryGetValue(
                cacheKey,
                out PasswordResetState? state) ||
            state == null)
        {
            throw new EmployeException(
                "The verification code is invalid or expired. Request a new code.");
        }

        if (!state.IsVerified)
        {
            throw new EmployeException(
                "Verify your email code before changing your password.");
        }

        // Confirm that the same code is being used.
        var submittedHash = HashResetCode(
            normalizedEmail,
            code);

        if (!CryptographicOperations.FixedTimeEquals(
                state.CodeHash,
                submittedHash))
        {
            memoryCache.Remove(cacheKey);

            throw new EmployeException(
                "The verification code is no longer valid. Request a new code.");
        }

        await using var db = await factory.CreateDbContextAsync();

        var employee = await db.Employes
            .FirstOrDefaultAsync(e =>
                e.Email.ToLower() == normalizedEmail);

        if (employee == null)
        {
            memoryCache.Remove(cacheKey);

            throw new EmployeException("Employee not found.");
        }

        employee.MotDePasseHash = PasswordHasher.Hash(newPassword);

        await db.SaveChangesAsync();

        // A successfully used code cannot be reused.
        memoryCache.Remove(cacheKey);
        memoryCache.Remove(GetResetCooldownKey(normalizedEmail));
    }

    // ============================================================
    // DELETE EMPLOYEE
    // ============================================================

    public async Task DeleteAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();

        var employee = await db.Employes
            .Include(e => e.ReservationsTraitees)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new EmployeException("Employee not found.");

        if (employee.ReservationsTraitees.Count > 0)
        {
            throw new EmployeException(
                $"This employee handled {employee.ReservationsTraitees.Count} reservation(s) and cannot be deleted. Deactivate the account instead.");
        }

        if (employee.Role == RoleEmploye.Administrateur &&
            employee.EstActif)
        {
            await EnsureAnotherAdminAsync(db, id);
        }

        db.Employes.Remove(employee);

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

    // ============================================================
    // PRIVATE HELPERS
    // ============================================================

    private static void Validate(Employe employee)
    {
        if (string.IsNullOrWhiteSpace(employee.Nom))
            throw new EmployeException("The last name is required.");

        if (string.IsNullOrWhiteSpace(employee.Prenom))
            throw new EmployeException("The first name is required.");

        if (!IsValidEmail(employee.Email))
            throw new EmployeException("The e-mail address is not valid.");
    }

    private static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%*-_";

        const string all = upper + lower + digits + symbols;

        // Guarantee at least one character from each category.
        var chars = new List<char>
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)],
            lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digits[RandomNumberGenerator.GetInt32(digits.Length)],
            symbols[RandomNumberGenerator.GetInt32(symbols.Length)]
        };

        while (chars.Count < 20)
        {
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);
        }

        // Cryptographically secure Fisher-Yates shuffle.
        for (var i = chars.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);

            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars.ToArray());
    }

    private static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) ||
            password.Length < MinPasswordLength)
        {
            throw new EmployeException(
                $"The password must contain at least {MinPasswordLength} characters.");
        }
    }

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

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

    private static bool IsValidResetCode(string? code)
    {
        return !string.IsNullOrWhiteSpace(code) &&
               code.Length == 6 &&
               code.All(char.IsDigit);
    }

    private static string GetResetCacheKey(string email)
    {
        return $"employee-password-reset:{email}";
    }

    private static string GetResetCooldownKey(string email)
    {
        return $"employee-password-reset-cooldown:{email}";
    }

    private static byte[] HashResetCode(string email, string code)
    {
        var value = $"{email}:{code}";

        return SHA256.HashData(
            Encoding.UTF8.GetBytes(value));
    }

    private static async Task EnsureAnotherAdminAsync(
        HotelDbContext db,
        int employeeId)
    {
        var anotherAdminExists = await db.Employes.AnyAsync(e =>
            e.Id != employeeId &&
            e.Role == RoleEmploye.Administrateur &&
            e.EstActif);

        if (!anotherAdminExists)
        {
            throw new EmployeException(
                "At least one active administrator must remain.");
        }
    }

    private static async Task<string> NextMatriculeAsync(
        HotelDbContext db)
    {
        var number = (await db.Employes
            .MaxAsync(e => (int?)e.Id) ?? 0) + 1;

        string candidate;

        do
        {
            candidate = $"EMP{number:000}";
            number++;
        }
        while (await db.Employes.AnyAsync(
                   e => e.Matricule == candidate));

        return candidate;
    }

    // ============================================================
    // PASSWORD RESET CACHE STATE
    // ============================================================

    private sealed class PasswordResetState
    {
        public required byte[] CodeHash { get; init; }

        public int Attempts { get; set; }

        public bool IsVerified { get; set; }
    }
}
