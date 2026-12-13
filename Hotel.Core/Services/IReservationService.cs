using Hotel.Core.Enums;
using Hotel.Core.Models;

using Client = Hotel.Core.Models.Client;

namespace Hotel.Core.Services;

public interface IReservationService
{
    Task<List<Reservation>> GetReservationsAsync(
        string? search = null,
        StatutReservation? status = null,
        CancellationToken cancellationToken = default);

    Task<Reservation?> GetWithDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<List<Reservation>> GetByClientAsync(
        int clientId,
        CancellationToken cancellationToken = default);

    Task<List<Client>> GetClientsAsync(
        CancellationToken cancellationToken = default);

    Task<List<Chambre>> GetAvailableRoomsAsync(
        DateTime arrival,
        DateTime departure,
        CancellationToken cancellationToken = default,
        int? excludeReservationId = null);

    Task<Reservation> CreateAsync(
        int clientId,
        IEnumerable<int> roomIds,
        DateTime arrival,
        DateTime departure,
        int guests,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        int reservationId,
        int clientId,
        IEnumerable<int> roomIds,
        DateTime arrival,
        DateTime departure,
        int guests,
        CancellationToken cancellationToken = default);

    Task ConfirmAsync(
        int reservationId,
        CancellationToken cancellationToken = default);

    Task CancelAsync(
        int reservationId,
        CancellationToken cancellationToken = default);
}