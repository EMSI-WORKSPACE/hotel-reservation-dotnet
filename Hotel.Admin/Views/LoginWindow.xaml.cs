
using System.Windows;
using System.Windows.Input;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Windows;

public partial class LoginWindow : Window
{
    private readonly IAuthService _auth;
    private readonly IEmployeService _employeeService;

    public LoginWindow(
        IAuthService auth,
        IEmployeService employeeService)
    {
        InitializeComponent();

        _auth = auth ?? throw new ArgumentNullException(nameof(auth));
        _employeeService = employeeService
            ?? throw new ArgumentNullException(nameof(employeeService));

        Loaded += (_, _) => EmailBox.Focus();
    }

    private void ForgotPassword_Click(object sender, RoutedEventArgs e)
    {
        var resetWindow = new ResetPasswordWindow(_employeeService)
        {
            Owner = this
        };

        resetWindow.ShowDialog();
    }

    private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            LoginButton_Click(sender, e);
        }
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;

        var email = EmailBox.Text.Trim();
        var password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            ErrorText.Text = "Enter your email and password.";
            return;
        }

        LoginButton.IsEnabled = false;

        try
        {
            var session = await _auth.LoginAdminAsync(email, password);

            if (session is null)
            {
                ErrorText.Text = "Invalid administrator credentials or this account is not an active administrator.";
                return;
            }

            // Keep the authenticated administrator as the current user.
            Session.CurrentUser = session.User;

            App.Services
                .GetRequiredService<MainWindow>()
                .Show();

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
