using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Helpers;
using Hotel.Core.Services;

namespace Hotel.Admin.Views;

// Clients sign up on the website: the back-office lists them, activates / deactivates accounts,
// and deletes only clients without reservations.
public partial class ClientsView : UserControl
{
    private const string AllNationalities = "All nationalities";

    // ===== Export (all pages, current filters and sort) =====
    private static readonly ExportColumn<ClientListItem>[] ExportColumns =
    [
        new("LastName", c => c.Nom),
        new("FirstName", c => c.Prenom),
        new("Email", c => c.Email),
        new("Phone", c => c.Telephone),
        new("CIN", c => c.Cin),
        new("Nationality", c => c.Nationalite),
        new("Registered", c => c.DateCreation),
        new("Reservations", c => c.NbReservations),
        new("Active", c => c.EstActif)
    ];

    private readonly IClientService _clients;
    private bool _descending;
    private bool _filtersReady;
    private bool _loading;
    private string _sortBy = "Nom";

    public ClientsView(IClientService clients)
    {
        InitializeComponent();
        _clients = clients;
        UpdateButtons();
    }

    private ClientListItem? Selected => Grid.SelectedItem as ClientListItem;

    private bool? SelectedStatus => StatusFilter.SelectedIndex switch
    {
        1 => true,
        2 => false,
        _ => null
    };

    private string? SelectedNationality =>
        NationalityFilter.SelectedItem is string n && n != AllNationalities ? n : null;

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadNationalitiesAsync();
        await LoadAsync();
    }

    private async Task LoadNationalitiesAsync()
    {
        try
        {
            var list = new List<string> { AllNationalities };
            list.AddRange(await _clients.GetNationalitesAsync());
            NationalityFilter.ItemsSource = list;
            NationalityFilter.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load nationalities: " + ex.Message, "Error", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _filtersReady = true;
        }
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        UpdateButtons();
        try
        {
            var result = await _clients.SearchAsync(Search.Text, SelectedStatus, SelectedNationality,
                _sortBy, _descending, Pager.Page, Pager.PageSize);
            Grid.ItemsSource = result.Items;
            Pager.Update(result);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load clients: " + ex.Message, "Error", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _loading = false;
            UpdateButtons();
        }
    }

    private void UpdateButtons()
    {
        ToggleButton.IsEnabled = DeleteButton.IsEnabled = !_loading && Selected is not null;
        ToggleButton.Content = Selected is { EstActif: false } ? "Activate" : "Deactivate";
    }

    private async void Search_SearchChanged(object? sender, EventArgs e)
    {
        Pager.Reset();
        await LoadAsync();
    }

    private async void Filter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_filtersReady) return;
        Pager.Reset();
        await LoadAsync();
    }

    private async void Pager_PageChanged(object? sender, EventArgs e)
    {
        await LoadAsync();
    }

    private async void Grid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        var key = e.Column.SortMemberPath;
        _descending = _sortBy == key && !_descending;
        _sortBy = key;
        foreach (var column in Grid.Columns) column.SortDirection = null;
        e.Column.SortDirection = _descending ? ListSortDirection.Descending : ListSortDirection.Ascending;
        await LoadAsync();
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateButtons();
    }

    private async void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } client) return;
        var activate = !client.EstActif;
        var verb = activate ? "Activate" : "Deactivate";
        var note = activate ? "" : "\nThe client will no longer be able to sign in on the website.";
        if (MessageBox.Show($"{verb} the account of {client.NomComplet}?{note}", $"{verb} client",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try
        {
            await _clients.SetActiveAsync(client.Id, activate);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{verb} failed: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // A client with reservations is never deleted: the user is offered to deactivate instead
    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } client) return;
        try
        {
            if (client.NbReservations > 0 || await _clients.HasReservationsAsync(client.Id))
            {
                if (!client.EstActif)
                {
                    MessageBox.Show(
                        $"{client.NomComplet} has reservations and cannot be deleted. The account is already inactive.",
                        "Cannot delete", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (MessageBox.Show(
                        $"{client.NomComplet} has reservations and cannot be deleted.\nDeactivate the account instead?",
                        "Cannot delete", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    await _clients.SetActiveAsync(client.Id, false);
                    await LoadAsync();
                }

                return;
            }

            if (MessageBox.Show($"Delete the client {client.NomComplet} ({client.Email})?\nThis cannot be undone.",
                    "Confirm delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

            await _clients.DeleteIfUnusedAsync(client.Id);
            await LoadAsync();
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Cannot delete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Delete failed: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        await ExportHelper.ExportListAsync(this, ExportButton, "clients", "Clients",
            async () => (await _clients.SearchAsync(Search.Text, SelectedStatus, SelectedNationality,
                _sortBy, _descending, 1, int.MaxValue)).Items,
            ExportColumns);
    }
}