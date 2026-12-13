namespace Hotel.Core.Services;

public interface IVoucherService
{
    /// <summary>Builds the reservation voucher PDF (shared by the admin app and the website).</summary>
    Task<VoucherFile> GenerateAsync(
        int reservationId,
        CancellationToken cancellationToken = default);
}