using Hotel.Core.Enums;
using Hotel.Core.Models;

namespace Hotel.Core.Services;

// One page of the employees list
public record EmployeesPage(List<Employe> Items, int TotalCount, int Page, int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

// Expected business problem (duplicate e-mail, weak password...). The screens show the message as is.
public class EmployeException(string message) : Exception(message);

public interface IEmployeService
{
    Task<EmployeesPage> GetPageAsync(string? search, RoleEmploye? role, bool? active,
        string sortBy, bool descending, int page, int pageSize);

    Task<Employe> CreateAsync(Employe employe, string password);
    Task UpdateAsync(Employe employe);
    Task SetActiveAsync(int id, bool active);
    Task ResetPasswordAsync(int id, string newPassword);
    Task DeleteAsync(int id);
}
