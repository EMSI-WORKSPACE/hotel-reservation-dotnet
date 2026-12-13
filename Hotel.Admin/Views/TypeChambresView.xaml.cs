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

public partial class TypeChambresView : UserControl
{
    // ===== Export (all pages, current search and sort). Headers match the import format. =====
    private static readonly ExportColumn<TypeChambre>[] ExportColumns =
    [
        new("Name", t => t.Nom),
        new("Description", t => t.Description),
        new("Capacity", t => t.Capacite),
        new("BasePrice", t => t.PrixBase)
    ];

    private readonly IImportService _import;
    private readonly ITypeChambreService _service;
    private bool _descending;
    private bool _loading;
    private string _sortBy = "Nom";

    public TypeChambresView(ITypeChambreService service, IImportService import)
    {
        InitializeComponent();
        _service = service;
        _import = import;
        UpdateButtons();
    }

    private TypeChambre? Selected => Grid.SelectedItem as TypeChambre;

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        UpdateButtons();
        try
        {
            var result = await _service.SearchAsync(Search.Text, _sortBy, _descending, Pager.Page, Pager.PageSize);
            Grid.ItemsSource = result.Items;
            Pager.Update(result);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not load room types: " + ex.Message, "Error", MessageBoxButton.OK,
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
        EditButton.IsEnabled = DeleteButton.IsEnabled = ImagesButton.IsEnabled = !_loading && Selected is not null;
    }

    private async void Search_SearchChanged(object? sender, EventArgs e)
    {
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

    private async Task OpenDialogAsync(TypeChambre? type)
    {
        var dialog = App.Services.GetRequiredService<TypeChambreDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Init(type);
        if (dialog.ShowDialog() == true) await LoadAsync();
    }

    private void Images_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } type) return;
        var dialog = App.Services.GetRequiredService<ImagesChambreDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Init(type);
        dialog.ShowDialog();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } type) return;

        var answer = MessageBox.Show(
            $"Delete room type \"{type.Nom}\"?\nIts tariffs and images will also be deleted.",
            "Confirm delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            await _service.DeleteIfUnusedAsync(type.Id);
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
        await ExportHelper.ExportListAsync(this, ExportButton, "room-types", "Room types",
            async () => (await _service.SearchAsync(Search.Text, _sortBy, _descending, 1, int.MaxValue)).Items,
            ExportColumns);
    }

    // ===== Import (.xlsx / .csv with the export headers). Rules are in IImportService. =====
    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (await ImportHelper.ImportFileAsync(this, ImportButton, "room types",
                "Name, Description, Capacity, BasePrice", rows => _import.ImportTypesChambreAsync(rows)))
            await LoadAsync();
    }
}