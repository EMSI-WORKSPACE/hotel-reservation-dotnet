namespace Hotel.Core.Services;

/// <summary>A generated voucher: the PDF bytes plus what is needed to save or e-mail it.</summary>
public sealed class VoucherFile
{
    public VoucherFile(
        string fileName,
        byte[] content,
        string reference,
        string clientName,
        string? clientEmail,
        int reservationId = 0)
    {
        FileName = fileName;
        Content = content;
        Reference = reference;
        ClientName = clientName;
        ClientEmail = clientEmail;
        ReservationId = reservationId;
    }

    public string FileName { get; }

    public byte[] Content { get; }

    public string Reference { get; }

    public string ClientName { get; }

    public string? ClientEmail { get; }

    public int ReservationId { get; }
}