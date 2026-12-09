using System.Windows;
using System.Windows.Controls;
using Hotel.Core.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Windows;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var user = Session.CurrentUser;
        if (user is null)               // opened without login: go back to the login window
        {
            App.Services.GetRequiredService<LoginWindow>().Show();
            Close();
            return;
        }

        UserText.Text = $"{user.Prenom} {user.Nom} ({user.Role})";

        // Only administrators manage employees
        EmployeesButton.Visibility = user.Role == RoleEmploye.Administrateur
            ? Visibility.Visible : Visibility.Collapsed;

        Show("Dashboard");
    }

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) Show(b.Tag?.ToString() ?? "");
    }

    // Placeholder: replace each case with the real view when it exists, for example
    // ContentArea.Content = App.Services.GetRequiredService<ClientsView>();
    private void Show(string page)
    {
        ContentArea.Content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = page, Style = (Style)FindResource("PageTitle") },
                new TextBlock { Text = "Coming soon.", Style = (Style)FindResource("MutedText") }
            }
        };
    }

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        Session.CurrentUser = null;
        App.Services.GetRequiredService<LoginWindow>().Show();
        Close();
    }
}