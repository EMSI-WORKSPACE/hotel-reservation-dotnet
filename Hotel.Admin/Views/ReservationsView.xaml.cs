
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Hotel.Admin.Dialogs;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Views;

public partial class ReservationsView : UserControl
{
    private readonly IReservationService _reservationService;

    private readonly ObservableCollection<ReservationRow> _reservations = [];

    private readonly DispatcherTimer _searchTimer;

    private CancellationTokenSource? _loadCts;

    private bool _isInitialized;
    private bool _isLoading;

    public ObservableCollection<ReservationRow> Reservations => _reservations;

    public ReservationsView(IReservationService reservationService)
    {
        InitializeComponent();

        _reservationService = reservationService
            ?? throw new ArgumentNullException(nameof(reservationService));

        DataContext = this;

        _searchTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };

        _searchTimer.Tick += SearchTimer_Tick;

        Loaded += ReservationsPage_Loaded;
        Unloaded += ReservationsPage_Unloaded;
    }

    private StatutReservation? SelectedStatus =>
        StatusCombo.SelectedItem is StatutReservation status
            ? status
            : null;

    private async void ReservationsPage_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        if (_isInitialized)
            return;

        StatusCombo.ItemsSource = new object[]
        {
            "Tous les statuts",
            StatutReservation.EnAttente,
            StatutReservation.Confirmee,
            StatutReservation.Annulee,
            StatutReservation.Terminee
        };

        StatusCombo.SelectedIndex = 0;

        _isInitialized = true;

        await LoadAsync();
    }
    
    
    private void ReservationsPage_Unloaded(
        object sender,
        RoutedEventArgs e)
    {
        _searchTimer.Stop();

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
    }

    private async Task LoadAsync()
    {
        if (_isLoading)
        {
            _loadCts?.Cancel();
        }

        var currentCts = new CancellationTokenSource();

        var previousCts = _loadCts;
        _loadCts = currentCts;

        previousCts?.Cancel();

        _isLoading = true;
        LoadingText.Visibility = Visibility.Visible;

        try
        {
            var items = await _reservationService.GetReservationsAsync(
                search: SearchBox.Text,
                status: SelectedStatus,
                cancellationToken: currentCts.Token);

            if (currentCts.IsCancellationRequested)
                return;

            _reservations.Clear();

            foreach (var reservation in items)
                _reservations.Add(new ReservationRow(reservation));

            TotalCount.Text = items.Count.ToString();

            PendingCount.Text = items.Count(r =>
                r.Statut == StatutReservation.EnAttente).ToString();

            ConfirmedCount.Text = items.Count(r =>
                r.Statut == StatutReservation.Confirmee).ToString();

            CancelledCount.Text = items.Count(r =>
                r.Statut == StatutReservation.Annulee).ToString();

            ReservationsGrid.SelectedItem = null;

            UpdateActions();
        }
        catch (OperationCanceledException)
        {
            // A newer search replaced this one.
        }
        catch (Exception ex)
        {
            if (!currentCts.IsCancellationRequested)
            {
                MessageBox.Show(
                    ex.Message,
                    "Chargement des réservations",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        finally
        {
            if (ReferenceEquals(_loadCts, currentCts))
            {
                _isLoading = false;
                LoadingText.Visibility = Visibility.Collapsed;
            }

            if (ReferenceEquals(_loadCts, currentCts))
                _loadCts = null;

            currentCts.Dispose();
        }
    }

    private void SearchBox_TextChanged(
        object sender,
        TextChangedEventArgs e)
    {
        if (!_isInitialized)
            return;

        _searchTimer.Stop();
        _searchTimer.Start();
    }

    private async void SearchTimer_Tick(object? sender, EventArgs e)
    {
        _searchTimer.Stop();
        await LoadAsync();
    }

    private async void StatusCombo_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (!_isInitialized)
            return;

        _searchTimer.Stop();
        await LoadAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        _searchTimer.Stop();
        await LoadAsync();
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ReservationCreateDialog(_reservationService)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() != true)
            return;

        await LoadAsync();

        MessageBox.Show(
            $"Réservation {dialog.CreatedReservation?.Reference} créée avec succès.",
            "Réservation créée",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private ReservationRow? Selected =>
        ReservationsGrid.SelectedItem as ReservationRow;

    private void ReservationsGrid_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        var row = Selected;

        if (row is null)
        {
            TrackingText.Text =
                "Sélectionnez une réservation pour afficher son suivi.";
        }
        else
        {
            TrackingText.Text =
                $"{row.Reference} • {row.Statut} • " +
                $"{row.DateArrivee:dd/MM/yyyy} → {row.DateDepart:dd/MM/yyyy} • " +
                $"{row.Rooms} • Payé : {row.Paid:N2} MAD / " +
                $"Reste : {row.Solde:N2} MAD";
        }

        UpdateActions();
    }

    private void UpdateActions()
    {
        var row = Selected;

        ConfirmButton.IsEnabled =
            row?.Statut == StatutReservation.EnAttente;

        CancelButton.IsEnabled =
            row is not null &&
            row.Statut is not (
                StatutReservation.Annulee or
                StatutReservation.Terminee);
    }

    private async void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        if (MessageBox.Show(
                $"Confirmer la réservation {row.Reference} ?",
                "Confirmation",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            await _reservationService.ConfirmAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Confirmation impossible",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        if (MessageBox.Show(
                $"Annuler la réservation {row.Reference} ?",
                "Annulation",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            await _reservationService.CancelAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Annulation impossible",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    public sealed class ReservationRow
    {
        private readonly Reservation _source;

        public ReservationRow(Reservation source)
        {
            _source = source;
        }

        public int Id => _source.Id;

        public string Reference => _source.Reference;

        public string ClientName =>
            $"{_source.Client?.Prenom} {_source.Client?.Nom}".Trim();

        public DateTime DateArrivee => _source.DateArrivee;

        public DateTime DateDepart => _source.DateDepart;

        public int NombrePersonnes => _source.NombrePersonnes;

        public decimal MontantTotal => _source.MontantTotal;

        public StatutReservation Statut => _source.Statut;

        public decimal Paid =>
            _source.Paiements?
                .Where(p => p.Statut == StatutPaiement.Valide)
                .Sum(p => p.Montant) ?? 0;

        public decimal Solde => MontantTotal - Paid;

        public string Rooms =>
            string.Join(", ",
                _source.Lignes?
                    .Select(l => l.Chambre?.Numero)
                    .Where(n => n is not null)
                ?? []);
    }
}
