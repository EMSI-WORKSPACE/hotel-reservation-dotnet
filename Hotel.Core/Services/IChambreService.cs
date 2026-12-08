using Hotel.Core.Models;

namespace Hotel.Core.Services;

public interface IChambreService : IService<Chambre>
{
    Task<List<Chambre>> GetDisponiblesAsync(DateTime arrivee, DateTime depart);
}
