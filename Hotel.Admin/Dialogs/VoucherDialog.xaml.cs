using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Hotel.Core.Services;
using Microsoft.Win32;

namespace Hotel.Admin.Dialogs;

public partial class VoucherDialog : Window
{
    private readonly IVoucherService _vouchers;
    private readonly IVoucherEmailSender? _emailSender;   // null until the e-mail feature is registered

    private int _reservationId;
    private VoucherFile? _file;
    private string? _tempPath;

    public VoucherDialog(IVoucherService vouchers, IVoucherEmailSender? emailSender = null)
    {
        InitializeComponent();
        _vouchers = vouchers ?? throw new ArgumentNullException(nameof(vouchers));
        _emailSender = emailSender;

        Loaded += async (_, _) => await GenerateAsync();
    }

    public void Init(int reservationId)
    {
        _reservationId = reservationId;
    }

    // =====================================================
    // GENERATION
    // =====================================================
    private async System.Threading.Tasks.Task GenerateAsync()
    {
        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            _file = await _vouchers.GenerateAsync(_reservationId);

            ReferenceText.Text = _file.Reference;
            ClientText.Text = string.IsNullOrWhiteSpace(_file.ClientName) ? "Client" : _file.ClientName;
            EmailText.Text = _file.ClientEmail ?? "Aucune adresse e-mail";
            StatusText.Text = $"PDF prêt : {_file.FileName} ({_file.Content.Length / 1024.0:N0} Ko)";

            OpenButton.IsEnabled = true;
            SaveButton.IsEnabled = true;
            UpdateEmailButton();
        }
        catch (Exception ex)
        {
            StatusText.Text = "";
            ErrorText.Text = "Impossible de générer le PDF : " + (ex.InnerException?.Message ?? ex.Message);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void UpdateEmailButton()
    {
        if (_emailSender is null)
        {
            EmailButton.IsEnabled = false;
            EmailButton.ToolTip = "L'envoi par e-mail n'est pas encore configuré.";
        }
        else if (string.IsNullOrWhiteSpace(_file?.ClientEmail))
        {
            EmailButton.IsEnabled = false;
            EmailButton.ToolTip = "Ce client n'a pas d'adresse e-mail.";
        }
        else
        {
            EmailButton.IsEnabled = true;
            EmailButton.ToolTip = $"Envoyer à {_file!.ClientEmail}";
        }
    }

    // =====================================================
    // OPEN (default PDF viewer)
    // =====================================================
    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (_file is null) return;
        ErrorText.Text = "";

        try
        {
            // New file name each time: the previous one may still be open (locked) in the PDF viewer
            _tempPath = Path.Combine(
                Path.GetTempPath(),
                $"{Path.GetFileNameWithoutExtension(_file.FileName)}-{DateTime.Now:HHmmss}.pdf");

            File.WriteAllBytes(_tempPath, _file.Content);

            Process.Start(new ProcessStartInfo(_tempPath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Impossible d'ouvrir le PDF : " + ex.Message;
        }
    }

    // =====================================================
    // DOWNLOAD (save as)
    // =====================================================
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_file is null) return;
        ErrorText.Text = "";

        var dialog = new SaveFileDialog
        {
            Title = "Enregistrer le bon de réservation",
            FileName = _file.FileName,
            DefaultExt = ".pdf",
            Filter = "Document PDF (*.pdf)|*.pdf",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            File.WriteAllBytes(dialog.FileName, _file.Content);
            StatusText.Text = "PDF enregistré : " + dialog.FileName;

            // open Explorer with the new file selected
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{dialog.FileName}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Impossible d'enregistrer le PDF : " + ex.Message;
        }
    }

    // =====================================================
    // E-MAIL (extension point: see IVoucherEmailSender)
    // =====================================================
    private async void Email_Click(object sender, RoutedEventArgs e)
    {
        if (_file is null || _emailSender is null || string.IsNullOrWhiteSpace(_file.ClientEmail)) return;
        ErrorText.Text = "";

        var question = $"Envoyer le bon {_file.Reference} à {_file.ClientEmail} ?";
        if (MessageBox.Show(question, "Envoi par e-mail", MessageBoxButton.YesNo, MessageBoxImage.Question)
            != MessageBoxResult.Yes) return;

        EmailButton.IsEnabled = false;
        try
        {
            await _emailSender.SendAsync(_file.ClientEmail, _file.ClientName, _file);
            StatusText.Text = $"E-mail envoyé à {_file.ClientEmail}.";
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Envoi impossible : " + (ex.InnerException?.Message ?? ex.Message);
        }
        finally
        {
            UpdateEmailButton();
        }
    }
}
