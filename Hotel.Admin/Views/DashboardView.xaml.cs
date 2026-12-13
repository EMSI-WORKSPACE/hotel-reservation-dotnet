using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Admin.Views;

public partial class DashboardView : UserControl
{
    private readonly IDbContextFactory<HotelDbContext> _contextFactory;
    private bool _isLoading;

    public DashboardView(IDbContextFactory<HotelDbContext> contextFactory)
    {
        InitializeComponent();
        _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
    }

    private async void DashboardView_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadDashboardAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await LoadDashboardAsync();
    }

    private async Task LoadDashboardAsync()
    {
        if (_isLoading) return;

        _isLoading = true;
        LoadingOverlay.Visibility = Visibility.Visible;

        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync();

            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var sixMonthsAgo = new DateTime(today.Year, today.Month, 1).AddMonths(-5);

            var reservations = await db.Reservations
                .AsNoTracking()
                .Include(r => r.Client)
                .OrderByDescending(r => r.DateCreation)
                .ToListAsync();

            var rooms = await db.Chambres.AsNoTracking().ToListAsync();
            var activeClients = await db.Clients.AsNoTracking()
                .CountAsync(c => c.EstActif);

            var validPayments = await db.Paiements.AsNoTracking()
                .Where(p => p.Statut == StatutPaiement.Valide)
                .ToListAsync();

            var monthlyRevenue = validPayments
                .Where(p => p.DatePaiement >= monthStart && p.DatePaiement < monthStart.AddMonths(1))
                .Sum(p => p.Montant);

            TotalReservationsText.Text = reservations.Count.ToString("N0");
            RevenueText.Text = monthlyRevenue.ToString("N0", CultureInfo.GetCultureInfo("fr-FR")) + " MAD";
            ActiveClientsText.Text = activeClients.ToString("N0");

            var occupiedRoomIds = await db.LignesReservation
                .AsNoTracking()
                .Where(l =>
                    l.Reservation.Statut != StatutReservation.Annulee &&
                    l.Reservation.DateArrivee.Date <= today &&
                    l.Reservation.DateDepart.Date > today)
                .Select(l => l.ChambreId)
                .Distinct()
                .ToListAsync();

            var activeRooms = rooms.Count(r => r.EstActive);
            var occupied = occupiedRoomIds.Count(id => rooms.Any(r => r.Id == id && r.EstActive));
            var available = Math.Max(0, activeRooms - occupied);
            var inactive = rooms.Count - activeRooms;
            var occupancy = activeRooms == 0 ? 0 : (double)occupied / activeRooms * 100;

            OccupancyText.Text = occupancy.ToString("0.#", CultureInfo.InvariantCulture) + "%";
            OccupancyHintText.Text = $"{occupied} occupied out of {activeRooms} active rooms";
            OccupiedRoomsText.Text = occupied.ToString();
            AvailableRoomsText.Text = available.ToString();
            InactiveRoomsText.Text = inactive.ToString();

            var totalRooms = Math.Max(1, rooms.Count);
            OccupiedProgress.Value = occupied * 100d / totalRooms;
            AvailableProgress.Value = available * 100d / totalRooms;
            InactiveProgress.Value = inactive * 100d / totalRooms;

            var statusData = Enum.GetValues<StatutReservation>()
                .Select(status => new
                {
                    Status = status.ToString(),
                    Count = reservations.Count(r => r.Statut == status),
                    Color = StatusColor(status)
                })
                .Where(x => x.Count > 0)
                .ToList();

            RenderStatusChart(statusData.Select(x => (x.Status, x.Count, x.Color)).ToList());

            var revenueData = Enumerable.Range(0, 6)
                .Select(i => sixMonthsAgo.AddMonths(i))
                .Select(month => (
                    Label: month.ToString("MMM", CultureInfo.GetCultureInfo("fr-FR")),
                    Value: validPayments
                        .Where(p => p.DatePaiement.Year == month.Year && p.DatePaiement.Month == month.Month)
                        .Sum(p => (double)p.Montant)))
                .ToList();

            var bookingData = Enumerable.Range(0, 6)
                .Select(i => sixMonthsAgo.AddMonths(i))
                .Select(month => (
                    Label: month.ToString("MMM", CultureInfo.GetCultureInfo("fr-FR")),
                    Value: (double)reservations.Count(r =>
                        r.DateCreation.Year == month.Year &&
                        r.DateCreation.Month == month.Month
                    ))).ToList();

            RevenueChart.Loaded += (_, _) => DrawLineChart(RevenueChart, revenueData);
            DrawLineChart(RevenueChart, revenueData);
            DrawBarChart(BookingsChart, bookingData);

            RecentReservationsGrid.ItemsSource = reservations.Take(7).Select(r => new RecentReservationRow
            {
                Reference = r.Reference,
                Client = $"{r.Client?.Prenom} {r.Client?.Nom}".Trim(),
                Arrival = r.DateArrivee.ToString("dd/MM/yyyy"),
                Departure = r.DateDepart.ToString("dd/MM/yyyy"),
                Amount = r.MontantTotal.ToString("N2", CultureInfo.GetCultureInfo("fr-FR")) + " MAD",
                Status = r.Statut.ToString()
            }).ToList();

            RecentCountText.Text = $"{Math.Min(7, reservations.Count)} of {reservations.Count} reservations";
            LastUpdatedText.Text = "Updated " + DateTime.Now.ToString("HH:mm");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Dashboard loading error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            _isLoading = false;
        }
    }

    private static Brush StatusColor(StatutReservation status)
    {
        return status switch
        {
            StatutReservation.Confirmee => new SolidColorBrush(Color.FromRgb(22, 163, 106)),
            StatutReservation.EnAttente => new SolidColorBrush(Color.FromRgb(233, 154, 45)),
            StatutReservation.Annulee => new SolidColorBrush(Color.FromRgb(220, 91, 91)),
            StatutReservation.Terminee => new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            _ => new SolidColorBrush(Color.FromRgb(126, 139, 158))
        };
    }

    private void RenderStatusChart(List<(string Label, int Count, Brush Color)> data)
    {
        StatusChart.Children.Clear();

        if (data.Count == 0)
        {
            StatusChart.Children.Add(new TextBlock
            {
                Text = "No reservations yet",
                Foreground = new SolidColorBrush(Color.FromRgb(123, 135, 152)),
                Margin = new Thickness(0, 24, 0, 24)
            });
            return;
        }

        var max = Math.Max(1, data.Max(x => x.Count));

        foreach (var item in data)
        {
            var row = new Grid { Margin = new Thickness(0, 7, 0, 7) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });

            var label = new TextBlock
            {
                Text = item.Label,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(89, 101, 121)),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(label, 0);
            row.Children.Add(label);

            var track = new Border
            {
                Height = 9,
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(Color.FromRgb(238, 242, 247)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Border
                {
                    Height = 9,
                    Width = Math.Max(4, 145d * item.Count / max),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(5),
                    Background = item.Color
                }
            };
            Grid.SetColumn(track, 1);
            row.Children.Add(track);

            var count = new TextBlock
            {
                Text = item.Count.ToString(),
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(23, 43, 77))
            };
            Grid.SetColumn(count, 2);
            row.Children.Add(count);

            StatusChart.Children.Add(row);
        }
    }

    private static void DrawLineChart(Canvas canvas, List<(string Label, double Value)> points)
    {
        canvas.Children.Clear();
        var width = Math.Max(300, canvas.ActualWidth);
        var height = Math.Max(150, canvas.ActualHeight);
        const double left = 38, right = 12, top = 12, bottom = 28;
        var plotWidth = width - left - right;
        var plotHeight = height - top - bottom;
        var max = Math.Max(1, points.Max(p => p.Value) * 1.2);

        for (var i = 0; i <= 3; i++)
        {
            var y = top + plotHeight * i / 3;
            canvas.Children.Add(new Line
            {
                X1 = left, X2 = width - right, Y1 = y, Y2 = y,
                Stroke = new SolidColorBrush(Color.FromRgb(235, 239, 245)),
                StrokeThickness = 1
            });
        }

        var polyline = new Polyline
        {
            Stroke = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            StrokeThickness = 3,
            StrokeLineJoin = PenLineJoin.Round
        };

        for (var i = 0; i < points.Count; i++)
        {
            var x = left + (points.Count == 1 ? plotWidth / 2 : plotWidth * i / (points.Count - 1));
            var y = top + plotHeight - points[i].Value / max * plotHeight;
            polyline.Points.Add(new Point(x, y));

            var dot = new Ellipse
            {
                Width = 8, Height = 8,
                Fill = Brushes.White,
                Stroke = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                StrokeThickness = 2
            };
            Canvas.SetLeft(dot, x - 4);
            Canvas.SetTop(dot, y - 4);
            canvas.Children.Add(dot);

            var label = new TextBlock
            {
                Text = points[i].Label,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(123, 135, 152))
            };
            Canvas.SetLeft(label, x - 12);
            Canvas.SetTop(label, height - 22);
            canvas.Children.Add(label);
        }

        canvas.Children.Insert(0, polyline);
    }

    private static void DrawBarChart(Canvas canvas, List<(string Label, double Value)> points)
    {
        canvas.Children.Clear();
        var width = Math.Max(280, canvas.ActualWidth);
        var height = Math.Max(140, canvas.ActualHeight);
        const double left = 18, right = 12, top = 10, bottom = 28;
        var plotWidth = width - left - right;
        var plotHeight = height - top - bottom;
        var max = Math.Max(1, points.Max(p => p.Value));
        var slot = plotWidth / Math.Max(1, points.Count);
        var barWidth = Math.Min(34, slot * 0.55);

        for (var i = 0; i < points.Count; i++)
        {
            var barHeight = Math.Max(2, points[i].Value / max * plotHeight);
            var bar = new Border
            {
                Width = barWidth,
                Height = barHeight,
                Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                CornerRadius = new CornerRadius(6, 6, 2, 2)
            };
            Canvas.SetLeft(bar, left + slot * i + (slot - barWidth) / 2);
            Canvas.SetTop(bar, top + plotHeight - barHeight);
            canvas.Children.Add(bar);

            var label = new TextBlock
            {
                Text = points[i].Label,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(123, 135, 152))
            };
            Canvas.SetLeft(label, left + slot * i + (slot - 28) / 2);
            Canvas.SetTop(label, height - 22);
            canvas.Children.Add(label);
        }
    }

    private sealed class RecentReservationRow
    {
        public string Reference { get; init; } = "";
        public string Client { get; init; } = "";
        public string Arrival { get; init; } = "";
        public string Departure { get; init; } = "";
        public string Amount { get; init; } = "";
        public string Status { get; init; } = "";
    }
}