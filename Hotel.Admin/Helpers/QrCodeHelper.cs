using System.IO;
using System.Windows.Media.Imaging;
using QRCoder;

namespace Hotel.Admin.Helpers;

// QR code images (QRCoder). Reuse GetPng for the voucher PDF.
public static class QrCodeHelper
{
    // PNG bytes of the QR code. pixelsPerModule 10 gives about 400-600 px for a reservation payload.
    public static byte[] GetPng(string text, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q, forceUtf8: true);
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule);
    }

    // Frozen bitmap for an Image control (safe to create off the UI thread)
    public static BitmapImage ToBitmap(byte[] png)
    {
        var bmp = new BitmapImage();
        using var stream = new MemoryStream(png);
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = stream;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
