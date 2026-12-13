using Hotel.Core.Enums;
using Hotel.Core.Models;

namespace Hotel.Core.Services;

public record EmployeesPage(
    List<Employe> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages =>
        PageSize <= 0
            ? 1
            : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public class EmployeException(string message) : Exception(message);

public interface IEmployeService
{
    Task<EmployeesPage> GetPageAsync(
        string? search,
        RoleEmploye? role,
        bool? active,
        string sortBy,
        bool descending,
        int page,
        int pageSize);

    Task<Employe> CreateAsync(Employe employe, string? password = null);

    Task UpdateAsync(Employe employe);

    Task SetActiveAsync(int id, bool active);

    Task ResetPasswordAsync(int id, string newPassword);

    Task RequestPasswordResetAsync(string email);

    Task VerifyPasswordResetCodeAsync(string email, string code);

    Task VerifyResetCodeAndChangePasswordAsync(
        string email,
        string code,
        string newPassword);

    Task DeleteAsync(int id);
}