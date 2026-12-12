using Hotel.Core.Models;

namespace Hotel.Core.Services;

public interface IClientService : IService<Client>
{
    

    Task<bool> SetActiveAsync(int id, bool isActive);
    
    Task<List<Client>> SearchAsync(string? search, bool? isActive);

}