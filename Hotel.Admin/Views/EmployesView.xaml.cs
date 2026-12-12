using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Dialogs;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Views;

public partial class EmployesView : UserControl
{
    private readonly IEmployeService _service;

    private string _sortBy = "Nom";
    private bool _sortDescending;
    private int _page = 1;
    private int _pageSize = 10;
    private int _loadVersion;       // ignores the answer of an outdated request
    private bool _ready;            // filters only reload once the first load is done

    public EmployesView(IEmployeService service)
    {
        InitializeComponent();
        _service = service;

        Loaded += async (_, _) =>
        {
            await LoadAsync();
            _ready = true;
        };
    }

    private Employe? Selected => EmployeesGrid.SelectedItem as Employe;

    // ---------- loading ----------
    private async Task LoadAsync()
    {
        var version = ++_loadVersion;
        LoadingText.Visibility = Visibility.Visible;
        try
        {
            RoleEmploye? role = RoleFilter.SelectedIndex switch
            {
                1 => RoleEmploye.Administrateur,
                2 => RoleEmploye.Receptionniste,
                _ => null
            };
            bool? active = StatusFilter.SelectedIndex switch
            {
                1 => true,
                2 => false,
                _ => null
            };

            var result = await _service.GetPageAsync(SearchBox.Text, role, active,
                _sortBy, _sortDescending, _page, _pageSize);
            if (version != _loadVersion) return;   // a newer request replaced this one

            _page = result.Page;
            EmployeesGrid.ItemsSource = result.Items;
            PageText.Text = $"Page {result.Page} / {result.TotalPages}  -  {result.TotalCount} employee(s)";
            PrevButton.IsEnabled = result.Page > 1;
            NextButton.IsEnabled = result.Page < result.TotalPages;
        }
        catch (Exception ex)
        {
            if (version == _loadVersion)
                MessageBox.Show("Could not load the employees: " + (ex.InnerException?.Message ?? ex.Message),
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (version == _loadVersion) LoadingText.Visibility = Visibility.Collapsed;
        }
    }

    private async Task ReloadFromFirstPageAsync()
    {
        _page = 1;
        await LoadAsync();
    }

    // ---------- search, filters, pagination ----------
    private async void Search_Click(object sender, RoutedEventArgs e) => await ReloadFromFirstPageAsync();

    private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await ReloadFromFirstPageAsync();
    }

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        await ReloadFromFirstPageAsync();
    }

    private async void PageSize_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        if (PageSizeBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Content?.ToString(), out var size))
        {
            _pageSize = size;
            await ReloadFromFirstPageAsync();
        }
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        _ready = false;                       // avoid one reload per control being reset
        SearchBox.Text = "";
        RoleFilter.SelectedIndex = 0;
        StatusFilter.SelectedIndex = 0;
        _ready = true;
        await ReloadFromFirstPageAsync();
    }

    private async void Prev_Click(object sender, RoutedEventArgs e)
    {
        _page = Math.Max(1, _page - 1);
        await LoadAsync();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        _page++;                              // the service corrects it if it is too high
        await LoadAsync();
    }

    // Sorting is done by the database (so it works across all pages), not by the grid itself
    private async void Grid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;

        var key = e.Column.SortMemberPath;
        if (string.IsNullOrEmpty(key)) return;

        if (_sortBy == key)
        {
            _sortDescending = !_sortDescending;
        }
        else
        {
            _sortBy = key;
            _sortDescending = false;
        }

        await ReloadFromFirstPageAsync();

        foreach (var column in EmployeesGrid.Columns) column.SortDirection = null;
        e.Column.SortDirection = _sortDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var hasSelection = Selected != null;
        EditButton.IsEnabled = hasSelection;
        ToggleActiveButton.IsEnabled = hasSelection;
        ResetPasswordButton.IsEnabled = hasSelection;
        DeleteButton.IsEnabled = hasSelection;
    }

    // Double-click on a row = edit (double-click on a header is ignored)
    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(EmployeesGrid, source) is DataGridRow
            && Selected != null)
        {
            Edit_Click(sender, e);
        }
    }

    // ---------- actions ----------
    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = App.Services.GetRequiredService<EmployeDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Setup(null);
        if (dialog.ShowDialog() == true) await LoadAsync();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } emp) return;

        var dialog = App.Services.GetRequiredService<EmployeDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Setup(emp);
        if (dialog.ShowDialog() == true) await LoadAsync();
    }

    private async void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } emp) return;

        var newState = !emp.EstActif;
        var question = newState
            ? $"Activate the account of {emp.Prenom} {emp.Nom}?"
            : $"Deactivate the account of {emp.Prenom} {emp.Nom}?\n\nThis person will no longer be able to log in.";
        if (!Confirm(question)) return;

        await RunAsync(async () =>
        {
            await _service.SetActiveAsync(emp.Id, newState);
            await LoadAsync();
        });
    }

    private void ResetPassword_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } emp) return;

        var dialog = App.Services.GetRequiredService<ResetPasswordDialog>();
        dialog.Owner = Window.GetWindow(this);
        dialog.Setup(emp);
        dialog.ShowDialog();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } emp) return;

        if (!Confirm($"Delete {emp.Prenom} {emp.Nom} permanently?\n\nThis cannot be undone.")) return;

        await RunAsync(async () =>
        {
            await _service.DeleteAsync(emp.Id);
            await LoadAsync();
        });
    }

    // ---------- helpers ----------
    private static async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (EmployeException ex)
        {
            MessageBox.Show(ex.Message, "Information", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error: " + (ex.InnerException?.Message ?? ex.Message),
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static bool Confirm(string message) =>
        MessageBox.Show(message, "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes;
}
