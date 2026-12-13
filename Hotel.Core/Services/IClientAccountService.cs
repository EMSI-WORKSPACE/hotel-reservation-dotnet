namespace Hotel.Core.Services;

// Website account of a client: registration, profile, password.
// Login itself is IAuthService.LoginClientAsync (clients only, active only, persistent 12 h session).
public interface IClientAccountService
{
    // Validates, checks that the e-mail is not used by any account (client or employee), hashes the
    // password with PasswordHasher and creates an active client. Returns the new client Id.
    // Throws ClientAccountException (Field = property name or null) with a readable message.
    Task<int> RegisterAsync(ClientRegistration registration, CancellationToken cancellationToken = default);

    // null when the client does not exist or is inactive
    Task<ClientProfile?> GetProfileAsync(int clientId, CancellationToken cancellationToken = default);

    // Same rules as registration (e-mail unique except for this client). Throws ClientAccountException.
    Task UpdateProfileAsync(int clientId, ClientProfile profile, CancellationToken cancellationToken = default);

    // Throws ClientAccountException when the current password is wrong or the new one is too weak.
    Task ChangePasswordAsync(int clientId, string currentPassword, string newPassword,
        CancellationToken cancellationToken = default);
}

public sealed class ClientProfile
{
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";
    public string Email { get; set; } = "";
    public string Telephone { get; set; } = "";
    public string Cin { get; set; } = "";
    public string Adresse { get; set; } = "";
    public string Nationalite { get; set; } = "";
    public DateTime DateCreation { get; set; }
}

public sealed class ClientRegistration
{
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";
    public string Email { get; set; } = "";
    public string Telephone { get; set; } = "";
    public string Cin { get; set; } = "";
    public string Adresse { get; set; } = "";
    public string Nationalite { get; set; } = "";
    public string MotDePasse { get; set; } = "";
}

public sealed class ClientAccountException(string message, string? field = null) : Exception(message)
{
    public string? Field { get; } = field;
}
