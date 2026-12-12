using System;
using System.Windows;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;

public partial class ResetPasswordDialog : Window
{
    private readonly IEmployeService _service;
    private Employe? _employe;

    public ResetPasswordDialog(IEmployeService service)
    {
        InitializeComponent();
        _service = service;
        Loaded += (_, _) => NewPasswordBox.Focus();
    }

    public void Setup(Employe employe)
    {
        _employe = employe;
        InfoText.Text = $"Choose a new password for {employe.Prenom} {employe.Nom}.";
        NewPasswordBox.Password = "";
        ConfirmBox.Password = "";
        ErrorText.Text = "";
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        if (_employe == null) return;

        if (NewPasswordBox.Password != ConfirmBox.Password)
        {
            ErrorText.Text = "The two passwords are not identical.";
            return;
        }

        SaveButton.IsEnabled = false;
        try
        {
            await _service.ResetPasswordAsync(_employe.Id, NewPasswordBox.Password);
            MessageBox.Show("The password has been changed.", "Information",
                MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (EmployeException ex)
        {
            ErrorText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Error: " + (ex.InnerException?.Message ?? ex.Message);
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }
}
