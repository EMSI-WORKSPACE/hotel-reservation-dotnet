using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Hotel.Admin.Helpers;
using Hotel.Core.Services;
using Microsoft.Win32;

namespace Hotel.Admin.Dialogs;

/// <summary>
///     Shows the QR code of a reservation, with save as PNG and copy to clipboard. Usage (reservations list):
///     var dialog = App.Services.GetRequiredService&lt;ReservationQrDialog&gt;();
///     dialog.Owner = Window.GetWindow(this);
///     dialog.Init(reservation.Id);
///     dialog.ShowDialog();
/// </summary>
public partial class ReservationQrDialog : Window
{
    private readonly IReservationService _reservations;
    private byte[]? _png;
    private string _reference = "";
    private int _reservationId;

    public ReservationQrDialog(IReservationService reservations)
    {
        InitializeComponent();
        _reservations = reservations;
    }

    // Call before ShowDialog.
    public void Init(int reservationId)
    {
        _reservationId = reservationId;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var reservation = await _reservations.GetWithDetailsAsync(_reservationId);
            if (reservation is null)
            {
                LoadingText.Text = "";
                ErrorText.Text = "This reservation no longer exists.";
                return;
            }

            _reference = reservation.Reference;
            TitleText.Text = $"Reservation {reservation.Reference}";
            var payload = ReservationQr.BuildPayload(reservation);
            PayloadBox.Text = payload;

            (_png, var bitmap) = await Task.Run(() =>
            {
                var png = QrCodeHelper.GetPng(payload);
                return (png, QrCodeHelper.ToBitmap(png));
            });
            QrImage.Source = bitmap;
            LoadingText.Text = "";
            SaveButton.IsEnabled = CopyButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            LoadingText.Text = "";
            ErrorText.Text = "Could not create the QR code: " + ex.Message;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_png is null) return;
        var dialog = new SaveFileDialog
        {
            Title = "Save QR code",
            Filter = "PNG image (*.png)|*.png",
            FileName = $"reservation-{(_reference.Length > 0 ? _reference : _reservationId.ToString())}-qr.png"
        };
        if (dialog.ShowDialog(this) != true) return;

        ErrorText.Text = "";
        try
        {
            await File.WriteAllBytesAsync(dialog.FileName, _png);
            MessageBox.Show(this, "QR code saved to:\n" + dialog.FileName, "Saved", MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not save the file: " + ex.Message;
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (QrImage.Source is not BitmapSource bitmap) return;
        try
        {
            Clipboard.SetImage(bitmap);
            ErrorText.Text = "";
        }
        catch (Exception ex) // clipboard busy (another app)
        {
            ErrorText.Text = "Could not copy: " + ex.Message;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}