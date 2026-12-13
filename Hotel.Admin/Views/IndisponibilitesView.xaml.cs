using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Dialogs;
using Hotel.Admin.Helpers;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Views;

public partial class IndisponibilitesView : UserControl
{
    // ===== Export (all pages, current filters and sort) =====
    private static readonly ExportColumn<Indisponibilite>[] ExportColumns =
    [
        new("Room", i => i.Chambre.Numero),
        new("From", i => i.DateDebut),
        new("AvailableAgain", i => i.DateFin),
        new("Reason", i => i.Motif)
    ];

    private readonly IChambreService _rooms;

    private readonly IIndisponibiliteService _service;
    private bool _descending;
    private bool _filtersReady;
    private bool _loading;
    private string _sortBy = "DateDebut";

    public IndisponibilitesView(IIndisponibiliteService service, IChambreService rooms)
    {
        InitializeComponent();
        _service = service;
        _rooms = rooms;
        UpdateButtons();
    }

    private Indisponibilite? Selected => Grid.SelectedItem as Indisponibilite;

    private int? SelectedRoomId => (RoomFilter.SelectedItem as RoomOption)?.Id;

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadRoomFilterAsync();
        await LoadAsync();
    }

    private async Task LoadRoomFilterAsync()
    {
        try
        {
            var rooms = await _rooms.GetAllAsync();
            var options = new List<RoomOption> { new(null, "All rooms") };
            options.AddRange(rooms.OrderBy(r => r.Numero).Select(r => new RoomOption(r.Id, "Room " + r.Numero)));
            RoomFilter.ItemsSource = options;
            RoomFilter.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load rooms: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
            var result = await _service.SearchAsync(Search.Text, SelectedRoomId, UpcomingBox.IsChecked == true,
                _sortBy, _descending, Pager.Page, Pager.PageSize);
            Grid.ItemsSource = result.Items;
            Pager.Update(result);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load unavailability periods: " + ex.Message, "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _loading = false;
            UpdateButtons();
        }
    }

    private void UpdateButtons()
    {
        AddButton.IsEnabled = !_loading;
        EditButton.IsEnabled = DeleteButton.IsEnabled = !_loading && Selected is not null;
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

    private async void UpcomingBox_Click(object sender, RoutedEventArgs e)
    {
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
        if (Selected is not null) await OpenDialogAsync(Selected);
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        await OpenDialogAsync(null);
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not null) await OpenDialogAsync(Selected);
    }

    private async Task OpenDialogAsync(Indisponibilite? item)
    {
        var dialog = App.Services.GetRequiredService<IndisponibiliteDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Init(item, SelectedRoomId);
        if (dialog.ShowDialog() == true) await LoadAsync();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        if (MessageBox.Show(
                $"Delete the unavailability of room {item.Chambre.Numero} " +
                $"({item.DateDebut:dd/MM/yyyy} - {item.DateFin:dd/MM/yyyy})?\nThe room will be bookable again for this period.",
                "Confirm delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        try
        {
            await _service.DeleteAsync(item.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Delete failed: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        await ExportHelper.ExportListAsync(this, ExportButton, "unavailability", "Unavailability",
            async () => (await _service.SearchAsync(Search.Text, SelectedRoomId, UpcomingBox.IsChecked == true,
                _sortBy, _descending, 1, int.MaxValue)).Items,
            ExportColumns);
    }

    private sealed record RoomOption(int? Id, string Name);
}