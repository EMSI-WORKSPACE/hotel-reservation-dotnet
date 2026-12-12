using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Dialogs;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Views;

public partial class ClientsView : UserControl
{
    private readonly IClientService _clientService;

    public ObservableCollection<Client> Clients { get; } = [];

    private bool _isLoading;

    public ClientsView(IClientService clientService)
    {
        InitializeComponent();

        _clientService = clientService
            ?? throw new ArgumentNullException(nameof(clientService));

        DataContext = this;

        Loaded += async (_, _) => await LoadClientsAsync();
    }

    private async Task LoadClientsAsync()
    {
        if (_isLoading) return;

        try
        {
            _isLoading = true;

            bool? active = StatusCombo.SelectedIndex switch
            {
                1 => true,
                2 => false,
                _ => null
            };

            var clients = await _clientService.SearchAsync(
                SearchBox.Text,
                active);

            Clients.Clear();

            foreach (var client in clients)
                Clients.Add(client);

            TotalCount.Text = Clients.Count.ToString();
            ActiveCount.Text = Clients.Count(c => c.EstActif).ToString();
            InactiveCount.Text = Clients.Count(c => !c.EstActif).ToString();

            TrackingText.Text =
                $"{Clients.Count} client(s) affiché(s).";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Impossible de charger les clients.\n\n{ex.Message}",
                "Erreur",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async void Refresh_Click(
        object sender, RoutedEventArgs e)
    {
        await LoadClientsAsync();
    }

    private async void SearchBox_TextChanged(
        object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
            await LoadClientsAsync();
    }

    private async void StatusCombo_SelectionChanged(
        object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
            await LoadClientsAsync();
    }

    private void ClientsGrid_SelectionChanged(
        object sender, SelectionChangedEventArgs e)
    {
        var selected = ClientsGrid.SelectedItem as Client;

        EditButton.IsEnabled = selected is not null;
        ToggleButton.IsEnabled = selected is not null;

        if (selected is null)
        {
            TrackingText.Text = "Sélectionnez un client.";
            return;
        }

        ToggleButton.Content =
            selected.EstActif ? "Désactiver" : "Activer";

        TrackingText.Text =
            $"Client sélectionné : {selected.Prenom} {selected.Nom}";
    }

    private async void Create_Click(
        object sender, RoutedEventArgs e)
    {
        var dialog = new ClientDialog(_clientService)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true)
            await LoadClientsAsync();
    }

    private async void Edit_Click(
        object sender, RoutedEventArgs e)
    {
        if (ClientsGrid.SelectedItem is not Client selected)
            return;

        var dialog = new ClientDialog(_clientService, selected)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true)
            await LoadClientsAsync();
    }

    private async void ToggleActive_Click(
        object sender, RoutedEventArgs e)
    {
        if (ClientsGrid.SelectedItem is not Client selected)
            return;

        var action = selected.EstActif ? "désactiver" : "activer";

        var result = MessageBox.Show(
            $"Voulez-vous vraiment {action} ce client ?",
            "Confirmation",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        try
        {
            await _clientService.SetActiveAsync(
                selected.Id,
                !selected.EstActif);

            await LoadClientsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Erreur",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}