
using System.Windows;
using Hotel.Core.Services;

namespace Hotel.Admin.Windows;

public partial class ResetPasswordWindow : Window
{
    private readonly IEmployeService employeeService;

    private bool isCodeVerified;
    private string? verifiedEmail;

    public ResetPasswordWindow(IEmployeService employeeService)
    {
        InitializeComponent();

        this.employeeService = employeeService
            ?? throw new ArgumentNullException(nameof(employeeService));
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // Size relative to the LOGIN WINDOW, not the desktop.
        if (Owner is { ActualWidth: > 0, ActualHeight: > 0 } owner)
        {
            Width = owner.ActualWidth * 0.90;
            Height = owner.ActualHeight * 0.90;
        }

        WindowStartupLocation = WindowStartupLocation.CenterOwner;
    }

    private async void SendCode_Click(object sender, RoutedEventArgs e)
    {
        var email = EmailTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(email))
        {
            ShowWarning("Please enter your employee email.");
            return;
        }

        SetBusy(true);

        try
        {
            ResetVerificationState();

            await employeeService.RequestPasswordResetAsync(email);

            CodeTextBox.IsEnabled = true;
            VerifyCodeButton.IsEnabled = true;

            VerificationStatusText.Text =
                "A verification code has been requested. Check your email.";
            VerificationStatusText.Foreground =
                System.Windows.Media.Brushes.DarkSlateBlue;

            MessageBox.Show(
                "If this email belongs to an employee account, a verification code has been sent.",
                "Verification",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (EmployeException ex)
        {
            ShowWarning(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void VerifyCode_Click(object sender, RoutedEventArgs e)
    {
        var email = EmailTextBox.Text.Trim();
        var code = CodeTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(email))
        {
            ShowWarning("Enter your employee email.");
            return;
        }

        if (code.Length != 6 || !code.All(char.IsDigit))
        {
            ShowWarning("Enter a valid six-digit verification code.");
            return;
        }

        VerifyCodeButton.IsEnabled = false;

        try
        {
            await employeeService.VerifyPasswordResetCodeAsync(email, code);

            isCodeVerified = true;
            verifiedEmail = email.ToLowerInvariant();

            // Lock identity and OTP fields after successful verification.
            EmailTextBox.IsEnabled = false;
            CodeTextBox.IsEnabled = false;
            SendCodeButton.IsEnabled = false;
            VerifyCodeButton.IsEnabled = false;

            // Enable password fields only after email verification.
            NewPasswordBox.IsEnabled = true;
            ConfirmPasswordBox.IsEnabled = true;
            ResetPasswordButton.IsEnabled = true;

            VerificationStatusText.Text =
                "Email successfully verified. You can now enter your new password.";

            VerificationStatusBorder.Background =
                new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(220, 252, 231));

            VerificationStatusText.Foreground =
                new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(22, 101, 52));

            NewPasswordBox.Focus();
        }
        catch (EmployeException ex)
        {
            VerifyCodeButton.IsEnabled = true;
            ShowWarning(ex.Message);
        }
        catch (Exception ex)
        {
            VerifyCodeButton.IsEnabled = true;
            ShowError(ex.Message);
        }
    }

    private async void ResetPassword_Click(object sender, RoutedEventArgs e)
    {
        if (!isCodeVerified || verifiedEmail == null)
        {
            ShowWarning("Verify your email before resetting your password.");
            return;
        }

        var email = EmailTextBox.Text.Trim();
        var code = CodeTextBox.Text.Trim();

        var password = NewPasswordBox.Password;
        var confirmation = ConfirmPasswordBox.Password;

        if (!string.Equals(
                email,
                verifiedEmail,
                StringComparison.OrdinalIgnoreCase))
        {
            ResetVerificationState();
            ShowWarning("Email changed. Please verify it again.");
            return;
        }

        if (string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(confirmation))
        {
            ShowWarning("Enter and confirm your new password.");
            return;
        }

        if (password.Length < 8)
        {
            ShowWarning("Your password must contain at least 8 characters.");
            return;
        }

        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            ShowWarning("The passwords do not match.");
            return;
        }

        SetBusy(true);

        try
        {
            await employeeService.VerifyResetCodeAndChangePasswordAsync(
                email,
                code,
                password);

            MessageBox.Show(
                "Your password has been changed successfully. You can now sign in.",
                "Password changed",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            DialogResult = true;
            Close();
        }
        catch (EmployeException ex)
        {
            ShowWarning(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ResetVerificationState()
    {
        isCodeVerified = false;
        verifiedEmail = null;

        NewPasswordBox.Clear();
        ConfirmPasswordBox.Clear();

        NewPasswordBox.IsEnabled = false;
        ConfirmPasswordBox.IsEnabled = false;
        ResetPasswordButton.IsEnabled = false;

        CodeTextBox.Clear();
        CodeTextBox.IsEnabled = false;
        VerifyCodeButton.IsEnabled = false;

        VerificationStatusText.Text =
            "Email verification is required.";

        VerificationStatusBorder.Background =
            new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(241, 245, 249));

        VerificationStatusText.Foreground =
            new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(100, 116, 139));
    }

    private void SetBusy(bool busy)
    {
        SendCodeButton.IsEnabled = !busy && !isCodeVerified;
        VerifyCodeButton.IsEnabled = !busy && !isCodeVerified &&
                                     CodeTextBox.IsEnabled;
        ResetPasswordButton.IsEnabled = !busy && isCodeVerified;
    }

    private static void ShowWarning(string message)
    {
        MessageBox.Show(
            message,
            "Validation",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}
