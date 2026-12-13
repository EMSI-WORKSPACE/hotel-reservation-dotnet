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

public partial class ChambresView : UserControl
{
    // ===== Export (all pages, current filters and sort). Headers match the import format. =====
    private static readonly ExportColumn<Chambre>[] ExportColumns =
    [
        new("Number", c => c.Numero),
        new("Floor", c => c.Etage),
        new("RoomType", c => c.TypeChambre.Nom),
        new("Active", c => c.EstActive),
        new("Capacity", c => c.TypeChambre.Capacite),
        new("BasePrice", c => c.TypeChambre.PrixBase)
    ];

    private readonly IImportService _import;

    private readonly IChambreService _rooms;
    private readonly ITypeChambreService _types;
    private bool _descending;
    private bool _filtersReady;
    private bool _loading;
    private string _sortBy = "Numero";

    public ChambresView(IChambreService rooms, ITypeChambreService types, IImportService import)
    {
        InitializeComponent();
        _rooms = rooms;
        _types = types;
        _import = import;
        UpdateButtons();
    }

    private Chambre? Selected => Grid.SelectedItem as Chambre;

    private int? SelectedTypeId => (TypeFilter.SelectedItem as TypeOption)?.Id;

    private bool? SelectedStatus => StatusFilter.SelectedIndex switch
    {
        1 => true,
        2 => false,
        _ => null
    };

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadTypeFilterAsync();
        await LoadAsync();
    }

    private async Task LoadTypeFilterAsync()
    {
        try
        {
            var types = await _types.GetAllAsync();
            var options = new List<TypeOption> { new(null, "All types") };
            options.AddRange(types.OrderBy(t => t.Nom).Select(t => new TypeOption(t.Id, t.Nom)));
            TypeFilter.ItemsSource = options;
            TypeFilter.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load room types: " + ex.Message, "Error", MessageBoxButton.OK,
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
            var result = await _rooms.SearchAsync(Search.Text, SelectedTypeId, SelectedStatus,
                _sortBy, _descending, Pager.Page, Pager.PageSize);
            Grid.ItemsSource = result.Items;
            Pager.Update(result);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load rooms: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _loading = false;
            UpdateButtons();
        }
    }

    private void UpdateButtons()
    {
        var hasSelection = !_loading && Selected is not null;
        AddButton.IsEnabled = !_loading;
        EditButton.IsEnabled = ToggleButton.IsEnabled = DeleteButton.IsEnabled = hasSelection;
        ToggleButton.Content = Selected is { EstActive: false } ? "Activate" : "Deactivate";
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

    // Sorting is done by the service (database), not by the DataGrid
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
        if (Selected is not { } room) return;
        var activate = !room.EstActive;
        var verb = activate ? "Activate" : "Deactivate";
        var note = activate ? "" : "\nIt will no longer be offered for new bookings.";
        if (MessageBox.Show($"{verb} room {room.Numero}?{note}", $"{verb} room",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try
        {
            await _rooms.SetActiveAsync(room.Id, activate);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{verb} failed: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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

    private async Task OpenDialogAsync(Chambre? room)
    {
        var dialog = App.Services.GetRequiredService<ChambreDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Init(room);
        if (dialog.ShowDialog() == true) await LoadAsync();
    }

    // Rooms with reservations are never deleted: the user is offered to deactivate instead
    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } room) return;
        try
        {
            if (await _rooms.HasReservationsAsync(room.Id))
            {
                if (!room.EstActive)
                {
                    MessageBox.Show(
                        $"Room {room.Numero} has reservations and cannot be deleted. It is already inactive.",
                        "Cannot delete", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (MessageBox.Show(
                        $"Room {room.Numero} has reservations and cannot be deleted.\nDeactivate it instead?",
                        "Cannot delete", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    await _rooms.SetActiveAsync(room.Id, false);
                    await LoadAsync();
                }

                return;
            }

            if (MessageBox.Show($"Delete room {room.Numero}?\nIts unavailability periods will also be deleted.",
                    "Confirm delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

            await _rooms.DeleteIfUnusedAsync(room.Id);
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
        await ExportHelper.ExportListAsync(this, ExportButton, "rooms", "Rooms",
            async () => (await _rooms.SearchAsync(Search.Text, SelectedTypeId, SelectedStatus,
                _sortBy, _descending, 1, int.MaxValue)).Items,
            ExportColumns);
    }

    // ===== Import (.xlsx / .csv with the export headers). Rules are in IImportService. =====
    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (await ImportHelper.ImportFileAsync(this, ImportButton, "rooms",
                "Number, Floor, RoomType, Active", rows => _import.ImportChambresAsync(rows)))
        {
            await LoadTypeFilterAsync();
            await LoadAsync();
        }
    }

    private sealed record TypeOption(int? Id, string Name);
}