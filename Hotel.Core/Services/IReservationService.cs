using Hotel.Core.Models;

namespace Hotel.Core.Services;

public interface IReservationService : IService<Reservation>
{
    Task<Reservation?> GetWithDetailsAsync(int id);
    Task<List<Reservation>> GetByClientAsync(int clientId);
}
