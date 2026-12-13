using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Views;
using Hotel.Core.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Windows;

public partial class MainWindow : Window
{
    private readonly IServiceScopeFactory _scopeFactory;
    private string? _currentPage;

    private IServiceScope? _currentPageScope;

    private bool _initialized;
    private bool _isLoggingOut;

    public MainWindow()
    {
        InitializeComponent();

        _scopeFactory = App.Services
            .GetRequiredService<IServiceScopeFactory>();

        Loaded += Window_Loaded;
        Closed += Window_Closed;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_initialized)
            return;

        _initialized = true;

        var user = Session.CurrentUser;

        // Authentication guard
        if (user is null)
        {
            RedirectToLogin();
            return;
        }

        UserText.Text = $"{user.Prenom} {user.Nom} ({user.Role})";

        // Authorization: only administrators manage employees.
        EmployeesButton.Visibility =
            user.Role == RoleEmploye.Administrateur
                ? Visibility.Visible
                : Visibility.Collapsed;

        NavigateTo("Dashboard");
    }

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
            return;

        var page = button.Tag?.ToString();

        if (string.IsNullOrWhiteSpace(page))
            return;

        // Protect administrator-only navigation.
        if (page == "Employees" &&
            Session.CurrentUser?.Role != RoleEmploye.Administrateur)
        {
            MessageBox.Show(
                "Vous n'avez pas l'autorisation d'accéder à cette page.",
                "Accès refusé",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        NavigateTo(page);
    }

    private void NavigateTo(string page)
    {
        if (_currentPage == page)
            return;

        IServiceScope? newScope = null;

        try
        {
            object content;

            switch (page)
            {
                case "Reservations":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<ReservationsView>();
                    break;

                case "Employees":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<EmployesView>();
                    break;

                case "Rooms":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<ChambresView>();
                    break;

                case "Room types":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<TypeChambresView>();
                    break;

                case "Clients":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<ClientsView>();
                    break;

                case "Tarifs":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<TarifsView>();
                    break;

                case "Unavailability":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<IndisponibilitesView>();
                    break;

                case "Alerts":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<AlertesView>();
                    break;

                case "Statistics":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<StatisticsView>();
                    break;

                case "Dashboard":
                    content = CreateDashboard();
                    break;
                
                
                case "Payments":
                    newScope = _scopeFactory.CreateScope();

                    content = newScope.ServiceProvider
                        .GetRequiredService<PaiementsView>();
                    break;

                default:
                    content = CreatePlaceholder(page);
                    break;
            }

            // Keep the old scope alive until its view is detached.
            var oldScope = _currentPageScope;

            ContentArea.Content = null;

            _currentPageScope = newScope;
            _currentPage = page;

            ContentArea.Content = content;

            // Ownership transferred to the current page.
            newScope = null;

            // Dispose old scoped dependencies after detaching old content.
            oldScope?.Dispose();
        }
        catch (Exception ex)
        {
            newScope?.Dispose();

            MessageBox.Show(
                $"Impossible d'ouvrir la page.\n\n{ex.Message}",
                "Erreur de navigation",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private UIElement CreatePlaceholder(string page)
    {
        return new StackPanel
        {
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock
                {
                    Text = page,
                    Style = (Style)FindResource("PageTitle")
                },

                new TextBlock
                {
                    Text = "Cette page sera bientôt disponible.",
                    Style = (Style)FindResource("MutedText"),
                    Margin = new Thickness(0, 10, 0, 0)
                }
            }
        };
    }

    private UIElement CreateDashboard()
    {
        return App.Services.GetRequiredService<DashboardView>();
    }


    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoggingOut)
            return;

        var result = MessageBox.Show(
            "Voulez-vous vraiment vous déconnecter ?",
            "Déconnexion",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        _isLoggingOut = true;

        Session.CurrentUser = null;

        RedirectToLogin();
    }

    private void RedirectToLogin()
    {
        var loginWindow =
            App.Services.GetRequiredService<LoginWindow>();

        loginWindow.Show();

        Close();
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        // Detach the current view before disposing its dependencies.
        ContentArea.Content = null;

        _currentPageScope?.Dispose();
        _currentPageScope = null;
        _currentPage = null;
    }
}