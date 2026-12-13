namespace Hotel.Core.Services;

public interface IVoucherNotifier
{
    /// <summary>Generates the voucher PDF and e-mails it to the client. Returns the generated file.</summary>
    Task<VoucherFile> SendVoucherAsync(
        int reservationId,
        CancellationToken cancellationToken = default);
}