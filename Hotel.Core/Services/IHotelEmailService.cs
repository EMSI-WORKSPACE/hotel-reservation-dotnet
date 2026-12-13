namespace Hotel.Core.Services;

/// <summary>
/// Hotel business notifications. Business services depend on this abstraction,
/// not on MailKit or SMTP implementation details.
/// </summary>
public interface IHotelEmailService
{
    Task SendReservationConfirmationAsync(int reservationId, CancellationToken cancellationToken = default);
    Task SendReservationCancellationAsync(int reservationId, CancellationToken cancellationToken = default);
    Task SendPaymentReceiptAsync(int reservationId, decimal amount, string paymentMethod,
        CancellationToken cancellationToken = default);
}
