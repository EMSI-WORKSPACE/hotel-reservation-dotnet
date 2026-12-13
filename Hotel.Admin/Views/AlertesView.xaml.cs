using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Helpers;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Views;

public partial class AlertesView : UserControl
{
    // ===== Export (all pages, current filters and sort) =====
    private static readonly ExportColumn<AlertRow>[] ExportColumns =
    [
        new("Date", a => a.DateCreation),
        new("Type", a => a.TypeLabel),
        new("Message", a => a.Message),
        new("Reservation", a => a.Reference),
        new("Status", a => a.StatusLabel)
    ];

    private readonly IAlerteService _alertes;
    private bool _descending = true;
    private bool _filtersReady;
    private bool _loading;
    private string _sortBy = "DateCreation";

    public AlertesView(IAlerteService alertes)
    {
        InitializeComponent();
        _alertes = alertes;

        var types = new List<TypeOption> { new(null, "All types") };
        types.AddRange(Enum.GetValues<TypeAlerte>().Select(t => new TypeOption(t, AlertRow.Label(t))));
        TypeFilter.ItemsSource = types;
        TypeFilter.SelectedIndex = 0;
        _filtersReady = true;
        UpdateButtons();
    }

    private AlertRow? Selected => Grid.SelectedItem as AlertRow;

    private TypeAlerte? SelectedType => (TypeFilter.SelectedItem as TypeOption)?.Type;

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        await GenerateAsync(false);
        await LoadAsync();
    }

    // Creates the missing alerts for today. showResult: tell the user how many were created.
    private async Task GenerateAsync(bool showResult)
    {
        try
        {
            var created = await _alertes.GenerateAsync(DateTime.Today);
            if (showResult)
                MessageBox.Show(created == 0 ? "No new alert." : $"{created} new alert(s).", "Alerts",
                    MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not check the reservations: " + ex.Message, "Error", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        UpdateButtons();
        try
        {
            var result = await _alertes.SearchAsync(Search.Text, SelectedType, UnreadOnly.IsChecked == true,
                _sortBy, _descending, Pager.Page, Pager.PageSize);
            Grid.ItemsSource = result.Items.Select(a => new AlertRow(a)).ToList();
            Pager.Update(result);

            var unread = await _alertes.CountUnreadAsync();
            SummaryText.Text = unread == 0
                ? "No unread alert."
                : $"{unread} unread alert(s). New reservations, arrivals and departures of the day, late payments.";
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load alerts: " + ex.Message, "Error", MessageBoxButton.OK,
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
        RefreshButton.IsEnabled = ReadAllButton.IsEnabled = !_loading;
        ReadButton.IsEnabled = !_loading && Selected is { EstLue: false };
        DeleteButton.IsEnabled = !_loading && Selected is not null;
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

    private async void Filter_Changed(object sender, RoutedEventArgs e)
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

    private async void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Selected is { EstLue: false } row) await MarkReadAsync(row);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshButton.IsEnabled = false;
        await GenerateAsync(true);
        await LoadAsync();
    }

    private async void MarkRead_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } row) await MarkReadAsync(row);
    }

    private async Task MarkReadAsync(AlertRow row)
    {
        try
        {
            await _alertes.MarkAsReadAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not update the alert: " + ex.Message, "Error", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void MarkAllRead_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Mark all alerts as read?", "Confirm", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await _alertes.MarkAllAsReadAsync();
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not update the alerts: " + ex.Message, "Error", MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        if (MessageBox.Show($"Delete this alert?\n\n{row.Message}", "Confirm delete", MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            await _alertes.DeleteAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Delete failed: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        await ExportHelper.ExportListAsync(this, ExportButton, "alerts", "Alerts",
            async () => (await _alertes.SearchAsync(Search.Text, SelectedType, UnreadOnly.IsChecked == true,
                    _sortBy, _descending, 1, int.MaxValue)).Items.Select(a => new AlertRow(a)).ToList(),
            ExportColumns);
    }

    private sealed record TypeOption(TypeAlerte? Type, string Name);

    // Display wrapper (English labels for the French enum values)
    private sealed class AlertRow(Alerte alerte)
    {
        public int Id => alerte.Id;
        public DateTime DateCreation => alerte.DateCreation;
        public string Message => alerte.Message;
        public bool EstLue => alerte.EstLue;
        public string TypeLabel => Label(alerte.Type);
        public string Reference => alerte.Reservation?.Reference ?? "";
        public string StatusLabel => alerte.EstLue ? "Read" : "New";

        public static string Label(TypeAlerte type) => type switch
        {
            TypeAlerte.NouvelleReservation => "New reservation",
            TypeAlerte.ArriveeDuJour => "Arrival today",
            TypeAlerte.DepartDuJour => "Departure today",
            TypeAlerte.PaiementEnRetard => "Late payment",
            _ => type.ToString()
        };
    }
}
