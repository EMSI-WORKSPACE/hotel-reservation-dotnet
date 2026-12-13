namespace Hotel.Core.Models;

/// <summary>
/// Returned once at login. Keep SessionToken securely on the client side.
/// </summary>
public sealed record AuthenticatedSession<TUser>(
    TUser User,
    string SessionToken,
    DateTime ExpiresAtUtc);
