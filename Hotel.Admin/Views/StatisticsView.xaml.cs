using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Helpers;
using Hotel.Core.Enums;
using Hotel.Core.Services;

namespace Hotel.Admin.Views;

// Occupancy and revenue dashboard. All figures come from IDashboardService (computed by the database).
public partial class StatisticsView : UserControl
{
    private static readonly CultureInfo Money = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly ExportColumn<OccupancyDay>[] DayColumns =
    [
        new("Date", d => d.Date),
        new("OccupiedRooms", d => d.Occupied),
        new("ActiveRooms", d => d.ActiveRooms),
        new("OccupancyPercent", d => Math.Round(d.Rate, 1))
    ];

    private readonly IDashboardService _dashboard;
    private List<OccupancyDay> _days = [];
    private bool _loading;
    private bool _settingPeriod;

    public StatisticsView(IDashboardService dashboard)
    {
        InitializeComponent();
        _dashboard = dashboard;
        PresetBox.SelectedIndex = 0; // This month
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private void Preset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var today = DateTime.Today;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        (DateTime From, DateTime To)? period = ((PresetBox.SelectedItem as ComboBoxItem)?.Tag as string) switch
        {
            "month" => (monthStart, monthStart.AddMonths(1).AddDays(-1)),
            "last30" => (today.AddDays(-29), today),
            "next30" => (today, today.AddDays(29)),
            "year" => (new DateTime(today.Year, 1, 1), new DateTime(today.Year, 12, 31)),
            _ => null
        };
        if (period is not { } p) return;

        _settingPeriod = true;
        FromPicker.SelectedDate = p.From;
        ToPicker.SelectedDate = p.To;
        _settingPeriod = false;
    }

    // Editing a date by hand switches the preset to "Custom"
    private void Date_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_settingPeriod) return;
        PresetBox.SelectionChanged -= Preset_SelectionChanged;
        PresetBox.SelectedIndex = PresetBox.Items.Count - 1;
        PresetBox.SelectionChanged += Preset_SelectionChanged;
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        ErrorText.Visibility = Visibility.Collapsed;

        if (FromPicker.SelectedDate is not { } from || ToPicker.SelectedDate is not { } to)
        {
            ShowError("Choose a start and an end date.");
            return;
        }

        if (to < from)
        {
            ShowError("The end date must be on or after the start date.");
            return;
        }

        if ((to - from).Days + 1 > DashboardLimits.MaxPeriodDays)
        {
            ShowError($"The period cannot be longer than {DashboardLimits.MaxPeriodDays} days.");
            return;
        }

        _loading = true;
        ApplyButton.IsEnabled = ExportButton.IsEnabled = false;
        StatusText.Text = "Loading...";
        try
        {
            var occupancy = await _dashboard.GetOccupancyAsync(from, to);
            var revenue = await _dashboard.GetRevenueAsync(from, to);
            ShowOccupancy(occupancy);
            ShowRevenue(revenue);
            StatusText.Text = "Updated " + DateTime.Now.ToString("HH:mm");
        }
        catch (Exception ex)
        {
            StatusText.Text = "";
            ShowError("Could not load the dashboard: " + ex.Message);
        }
        finally
        {
            _loading = false;
            ApplyButton.IsEnabled = ExportButton.IsEnabled = true;
        }
    }

    private void ShowOccupancy(OccupancyReport r)
    {
        TodayRateText.Text = Percent(r.RateToday);
        TodayHintText.Text = $"{r.OccupiedToday} of {r.ActiveRooms} active rooms";
        PeriodRateText.Text = Percent(r.Rate);
        PeriodHintText.Text = $"{r.NightsBooked} of {r.NightsAvailable} room-nights";
        MovesText.Text = $"{r.ArrivalsToday} / {r.DeparturesToday}";

        OccupancyTypeGrid.ItemsSource = r.ByType;
        _days = r.Days;
        DayGrid.ItemsSource = _days;
    }

    private void ShowRevenue(RevenueReport r)
    {
        CollectedText.Text = Mad(r.Collected);
        CollectedHintText.Text = $"Pending {Mad(r.Pending)} · Refunded {Mad(r.Refunded)}";
        RoomRevenueText.Text = Mad(r.RoomRevenue);
        RoomRevenueHintText.Text = $"{r.NightsBooked} night(s) booked";
        AdrText.Text = Mad(r.AverageDailyRate);
        RevParText.Text = Mad(r.RevenuePerAvailableRoom);
        OutstandingText.Text = Mad(r.Outstanding);
        OutstandingHintText.Text = $"{r.UnpaidReservations} reservation(s) arriving in the period";

        RevenueTypeGrid.ItemsSource = r.ByType;
        MonthGrid.ItemsSource = r.ByMonth;
        ModeGrid.ItemsSource = r.ByMode.Select(m => new { Label = ModeLabel(m.Mode), m.Payments, m.Amount }).ToList();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_days.Count == 0)
        {
            MessageBox.Show("Nothing to export. Load a period first.", "Export", MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var rows = _days;
        await ExportHelper.ExportListAsync(this, ExportButton, "occupancy", "Occupancy",
            () => Task.FromResult(rows), DayColumns);
    }

    private static string Percent(double value) => value.ToString("0.#", CultureInfo.InvariantCulture) + " %";

    private static string Mad(decimal value) => value.ToString("N2", Money) + " MAD";

    private static string ModeLabel(ModePaiement mode) => mode switch
    {
        ModePaiement.Especes => "Cash",
        ModePaiement.Carte => "Card",
        ModePaiement.Virement => "Bank transfer",
        _ => mode.ToString()
    };
}
