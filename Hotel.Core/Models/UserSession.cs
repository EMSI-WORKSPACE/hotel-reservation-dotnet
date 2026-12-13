namespace Hotel.Core.Models;

/// <summary>
/// Persistent login session. The raw session token is never stored.
/// UserId points to the shared Utilisateur table (TPH inheritance).
/// </summary>
public sealed class UserSession
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string UserType { get; set; } = ""; // "Admin" or "Client"
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
