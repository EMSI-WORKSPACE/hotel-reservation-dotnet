using System.Windows;
using System.Windows.Input;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Windows;

public partial class LoginWindow : Window
{
    private readonly IAuthService _auth;

    public LoginWindow(IAuthService auth)
    {
        InitializeComponent();
        _auth = auth;
        EmailBox.Focus();
    }

    private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) LoginButton_Click(sender, e);
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        if (string.IsNullOrWhiteSpace(EmailBox.Text) || PasswordBox.Password.Length == 0)
        {
            ErrorText.Text = "Enter your email and password.";
            return;
        }

        LoginButton.IsEnabled = false;
        try
        {
            var user = await _auth.LoginAsync(EmailBox.Text, PasswordBox.Password);
            if (user is null)
            {
                ErrorText.Text = "Wrong email or password.";
                return;
            }

            Session.CurrentUser = user;
            App.Services.GetRequiredService<MainWindow>().Show();
            Close();
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Error: " + ex.Message;
        }
        finally
        {
            LoginButton.IsEnabled = true;
        }
    }
}