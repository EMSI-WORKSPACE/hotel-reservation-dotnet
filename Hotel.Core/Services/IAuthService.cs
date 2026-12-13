using Hotel.Core.Models;

using Client = Hotel.Core.Models.Client;

namespace Hotel.Core.Services;

public interface IAuthService
{
    // Existing API retained for backward compatibility.
    Task<Employe?> LoginAsync(string email, string password);
    Task EnsureDefaultAdminAsync();

    // New role-separated login APIs. Both create a persistent 12-hour session.
    Task<AuthenticatedSession<Employe>?> LoginAdminAsync(
        string email, string password, CancellationToken cancellationToken = default);

    Task<AuthenticatedSession<Client>?> LoginClientAsync(
        string email, string password, CancellationToken cancellationToken = default);

    // Validate or revoke a persistent session token.
    Task<bool> ValidateSessionAsync(
        string sessionToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(
        string sessionToken, CancellationToken cancellationToken = default);
}
