namespace Hotel.Core.Services;

public sealed class VoucherNotifier(
    IVoucherService vouchers,
    IVoucherEmailSender emailSender) : IVoucherNotifier
{
    public async Task<VoucherFile> SendVoucherAsync(
        int reservationId,
        CancellationToken cancellationToken = default)
    {
        var file = await vouchers.GenerateAsync(reservationId, cancellationToken);

        if (string.IsNullOrWhiteSpace(file.ClientEmail))
            throw new InvalidOperationException("Ce client n'a pas d'adresse e-mail.");

        await emailSender.SendAsync(file.ClientEmail, file.ClientName, file, cancellationToken);

        return file;
    }
}