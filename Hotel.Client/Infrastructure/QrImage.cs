using Hotel.Core.Models;
using Hotel.Core.Services;
using QRCoder;

namespace Hotel.Client.Infrastructure;

// QR code of a reservation (same text as the admin app and the voucher: ReservationQr.BuildPayload),
// as a data URI to put directly in an <img>. Nothing is stored.
public static class QrImage
{
    // Needs Client and Lignes.Chambre loaded
    public static string DataUri(Reservation reservation)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(ReservationQr.BuildPayload(reservation), QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(8);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }
}
