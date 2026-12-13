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

public partial class TarifsView : UserControl
{
    // ===== Export (all pages, current filters and sort) =====
    private static readonly ExportColumn<Tarif>[] ExportColumns =
    [
        new("RoomType", t => t.TypeChambre.Nom),
        new("Label", t => t.Libelle),
        new("From", t => t.DateDebut),
        new("To", t => t.DateFin),
        new("PricePerNight", t => t.PrixParNuit),
        new("BasePrice", t => t.TypeChambre.PrixBase)
    ];

    private readonly ITarifService _tarifs;
    private readonly ITypeChambreService _types;
    private bool _descending;
    private bool _filtersReady;
    private bool _loading;
    private string _sortBy = "DateDebut";

    public TarifsView(ITarifService tarifs, ITypeChambreService types)
    {
        InitializeComponent();
        _tarifs = tarifs;
        _types = types;
        UpdateButtons();
    }

    private Tarif? Selected => Grid.SelectedItem as Tarif;

    private int? SelectedTypeId => (TypeFilter.SelectedItem as TypeOption)?.Id;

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
            var options = new List<TypeOption> { new(null, "All room types") };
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
            var result = await _tarifs.SearchAsync(Search.Text, SelectedTypeId, _sortBy, _descending,
                Pager.Page, Pager.PageSize);
            Grid.ItemsSource = result.Items;
            Pager.Update(result);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load tariffs: " + ex.Message, "Error", MessageBoxButton.OK,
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

    private async Task OpenDialogAsync(Tarif? tarif)
    {
        var dialog = App.Services.GetRequiredService<TarifDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Init(tarif, SelectedTypeId);
        if (dialog.ShowDialog() == true) await LoadAsync();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } tarif) return;
        if (MessageBox.Show(
                $"Delete the tariff \"{tarif.Libelle}\" ({tarif.DateDebut:dd/MM/yyyy} - {tarif.DateFin:dd/MM/yyyy}) of {tarif.TypeChambre.Nom}?\n" +
                "Existing reservations keep the price they were booked with.",
                "Confirm delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        try
        {
            await _tarifs.DeleteAsync(tarif.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Delete failed: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        await ExportHelper.ExportListAsync(this, ExportButton, "tariffs", "Tariffs",
            async () => (await _tarifs.SearchAsync(Search.Text, SelectedTypeId, _sortBy, _descending,
                1, int.MaxValue)).Items,
            ExportColumns);
    }

    private sealed record TypeOption(int? Id, string Name);
}