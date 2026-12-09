using Hotel.Core.Models;

namespace Hotel.Core.Services;

public interface IEmailService
{
    Task<EmailNotification> SendAsync(string to, string subject, string htmlBody, int? reservationId = null);
    Task SendReservationConfirmationAsync(int reservationId);
    Task<int> RetryFailedAsync();   // resend emails with status Echec, returns how many succeeded
}