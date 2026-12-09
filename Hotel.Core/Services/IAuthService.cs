using Hotel.Core.Models;

namespace Hotel.Core.Services;

public interface IAuthService
{
    Task<Employe?> LoginAsync(string email, string password);
    Task EnsureDefaultAdminAsync();
}