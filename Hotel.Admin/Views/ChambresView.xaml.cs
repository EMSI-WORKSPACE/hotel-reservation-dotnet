using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Views;

public partial class ChambresView : UserControl
{
    private sealed record TypeOption(int? Id, string Name);

    private readonly IChambreService _rooms;
    private readonly ITypeChambreService _types;
    private string _sortBy = "Numero";
    private bool _descending;
    private bool _loading;
    private bool _filtersReady;

    public ChambresView(IChambreService rooms, ITypeChambreService types)
    {
        InitializeComponent();
        _rooms = rooms;
        _types = types;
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
            MessageBox.Show("Could not load room types: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
        ToggleButton.IsEnabled = hasSelection;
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

    private async void Pager_PageChanged(object? sender, EventArgs e) => await LoadAsync();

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

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateButtons();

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
}
