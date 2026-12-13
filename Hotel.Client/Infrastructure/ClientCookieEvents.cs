using System.Security.Claims;
using Hotel.Core.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Hotel.Client.Infrastructure;

public static class ClientClaims
{
    public const string ClientId = "ClientId";
    public const string SessionToken = "SessionToken";

    // Id of the logged-in client, always taken from the authentication cookie (never from the URL)
    public static int? GetClientId(this ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true &&
        int.TryParse(user.FindFirstValue(ClientId), out var id)
            ? id
            : null;
}

// Checks the persistent session on each request: expired, revoked (logout) or deactivated account
// => the cookie is rejected and the client is sent back to the login page.
public sealed class ClientCookieEvents(IAuthService auth, ILogger<ClientCookieEvents> logger)
    : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var token = context.Principal?.FindFirstValue(ClientClaims.SessionToken);
        var valid = false;
        try
        {
            valid = !string.IsNullOrEmpty(token) && context.Principal?.GetClientId() is not null &&
                    await auth.ValidateSessionAsync(token, context.HttpContext.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Session validation failed");
        }

        if (!valid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
