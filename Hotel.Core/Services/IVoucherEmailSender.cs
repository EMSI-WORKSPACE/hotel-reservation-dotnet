namespace Hotel.Core.Services;

/// <summary>
/// Sends the voucher PDF to the client by e-mail (implemented by VoucherEmailSender).
/// The "Envoyer par e-mail" button of the voucher dialog is enabled when it is registered.
/// </summary>
public interface IVoucherEmailSender
{
    Task SendAsync(
        string toEmail,
        string toName,
        VoucherFile voucher,
        CancellationToken cancellationToken = default);
}