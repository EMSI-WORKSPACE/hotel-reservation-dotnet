
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Hotel.Admin.Dialogs;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Views;

public partial class ReservationsView : UserControl
{
    private static readonly TimeSpan SearchDelay =
        TimeSpan.FromMilliseconds(350);

    private readonly IReservationService _reservationService;
    private readonly DispatcherTimer _searchTimer;
    

    private bool _isLoading;
    private bool _reloadRequested;

    public ObservableCollection<ReservationRow> Reservations { get; } = [];

    private ReservationRow? Selected =>
        ReservationsGrid.SelectedItem as ReservationRow;

    private StatutReservation? SelectedStatus =>
        StatusCombo.SelectedItem is StatutReservation status
            ? status
            : null;

    public ReservationsView(IReservationService reservationService)
    {
        InitializeComponent();

        _reservationService = reservationService
            ?? throw new ArgumentNullException(nameof(reservationService));

        DataContext = this;

        ReservationsGrid.ItemsSource = Reservations;
        StatusCombo.ItemsSource = Enum.GetValues<StatutReservation>();

        _searchTimer = new DispatcherTimer
        {
            Interval = SearchDelay
        };

        _searchTimer.Tick += SearchTimer_Tick;

        Loaded += ReservationsView_Loaded;
        Unloaded += ReservationsView_Unloaded;
    }

    // =========================================================
    // LIFECYCLE
    // =========================================================

    private async void ReservationsView_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        Loaded -= ReservationsView_Loaded;
        await LoadAsync();
    }

    private void ReservationsView_Unloaded(
        object sender,
        RoutedEventArgs e)
    {
        _searchTimer.Stop();
    }

    // =========================================================
    // LOADING
    // =========================================================

    private async Task LoadAsync()
    {
        if (_isLoading)
        {
            _reloadRequested = true;
            return;
        }

        _isLoading = true;
        SetLoadingState(true);

        try
        {
            do
            {
                _reloadRequested = false;

                var selectedId = Selected?.Id;
                var searchTerm = SearchBox.Text?.Trim() ?? string.Empty;
                var selectedStatus = SelectedStatus;

                var items = await _reservationService.GetReservationsAsync(
                    searchTerm,
                    selectedStatus);

                Reservations.Clear();

                foreach (var reservation in items)
                    Reservations.Add(new ReservationRow(reservation));

                UpdateCounters(items);
                RestoreSelection(selectedId);
                UpdateTracking();
                UpdateActions();

            } while (_reloadRequested);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, "Erreur de chargement");
        }
        finally
        {
            _isLoading = false;
            SetLoadingState(false);
            UpdateActions();
        }
    }

    private void SetLoadingState(bool isLoading)
    {
        LoadingText.Visibility = isLoading
            ? Visibility.Visible
            : Visibility.Collapsed;

        ReservationsGrid.IsEnabled = !isLoading;

        EditButton.IsEnabled = !isLoading && Selected is not null;
        PaymentButton.IsEnabled = !isLoading && Selected is not null;
        QrButton.IsEnabled = !isLoading && Selected is not null;
        ConfirmButton.IsEnabled = !isLoading && Selected is not null;
        CancelButton.IsEnabled = !isLoading && Selected is not null;
        VoucherButton.IsEnabled = !isLoading && Selected is not null;

    }

    private void RestoreSelection(int? selectedId)
    {
        ReservationsGrid.SelectedItem = selectedId.HasValue
            ? Reservations.FirstOrDefault(r => r.Id == selectedId.Value)
            : null;
    }

    // =========================================================
    // STATISTICS
    // =========================================================

    private void UpdateCounters(IReadOnlyCollection<Reservation> items)
    {
        TotalCount.Text = items.Count.ToString();

        PendingCount.Text = items.Count(r =>
            r.Statut == StatutReservation.EnAttente).ToString();

        ConfirmedCount.Text = items.Count(r =>
            r.Statut == StatutReservation.Confirmee).ToString();

        CancelledCount.Text = items.Count(r =>
            r.Statut == StatutReservation.Annulee).ToString();
    }

    // =========================================================
    // SEARCH AND FILTERS
    // =========================================================

    private async void Refresh_Click(
        object sender,
        RoutedEventArgs e)
    {
        _searchTimer.Stop();
        await LoadAsync();
    }

    private async void StatusCombo_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isLoading)
            return;

        _searchTimer.Stop();
        await LoadAsync();
    }

    private void SearchBox_TextChanged(
        object sender,
        TextChangedEventArgs e)
    {
        if (!IsLoaded)
            return;

        _searchTimer.Stop();
        _searchTimer.Start();
    }

    private async void SearchTimer_Tick(
        object? sender,
        EventArgs e)
    {
        _searchTimer.Stop();
        await LoadAsync();
    }

    // =========================================================
    // SELECTION AND TRACKING
    // =========================================================

    private void ReservationsGrid_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateTracking();
        UpdateActions();
    }

    private void UpdateTracking()
    {
        if (Selected is not { } row)
        {
            TrackingText.Text =
                Reservations.Count == 0
                    ? "Aucune réservation trouvée."
                    : "Sélectionnez une réservation pour afficher son suivi.";

            return;
        }

        TrackingText.Text =
            $"{row.Reference} • {row.Statut} • " +
            $"{row.DateArrivee:dd/MM/yyyy} → {row.DateDepart:dd/MM/yyyy} • " +
            $"Chambres : {row.Rooms} • " +
            $"Total : {row.MontantTotal:N2} MAD • " +
            $"Payé : {row.Paid:N2} MAD • " +
            $"Reste : {row.Solde:N2} MAD";
    }

    // =========================================================
    // ACTION AVAILABILITY
    // =========================================================

    private void UpdateActions()
    {
        var row = Selected;

        var canModify = row is not null &&
                        row.Statut is not (
                            StatutReservation.Annulee or
                            StatutReservation.Terminee);

        EditButton.IsEnabled = !_isLoading && canModify;

        QrButton.IsEnabled = !_isLoading && row is not null;

        VoucherButton.IsEnabled = !_isLoading && row is not null;


        PaymentButton.IsEnabled =
            !_isLoading &&
            canModify &&
            row!.Solde > 0m;

        ConfirmButton.IsEnabled =
            !_isLoading &&
            row?.Statut == StatutReservation.EnAttente;

        CancelButton.IsEnabled =
            !_isLoading &&
            canModify;
    }

    // =========================================================
    // CREATE
    // =========================================================

    private async void Create_Click(
        object sender,
        RoutedEventArgs e)
    {
        try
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
        catch (Exception ex)
        {
            ShowError(ex.Message, "Création impossible");
        }
    }

    // =========================================================
    // EDIT
    // =========================================================

    private async void Edit_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        try
        {
            var dialog = new ReservationEditDialog(
                _reservationService,
                row.Id)
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() != true)
                return;

            await LoadAsync();

            MessageBox.Show(
                "La réservation a été modifiée avec succès.",
                "Modification réussie",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, "Modification impossible");
        }
    }

    // =========================================================
    // PAYMENT
    // =========================================================

    private async void Payment_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        if (row.Solde <= 0m)
        {
            ShowError(
                "Cette réservation est déjà entièrement payée.",
                "Paiement impossible");

            return;
        }

        try
        {
            var dialog =
                App.Services.GetRequiredService<PaymentDialog>();

            dialog.Owner = Window.GetWindow(this);
            dialog.Init(row.Id);

            if (dialog.ShowDialog() == true)
                await LoadAsync();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, "Erreur de paiement");
        }
    }

    // =========================================================
    // QR CODE
    // =========================================================

    private void Qr_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        try
        {
            var dialog =
                App.Services.GetRequiredService<ReservationQrDialog>();

            dialog.Owner = Window.GetWindow(this);
            dialog.Init(row.Id);
            dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, "Erreur QR Code");
        }
    }
    
    
    private void Voucher_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        try
        {
            var dialog = App.Services.GetRequiredService<VoucherDialog>();

            dialog.Owner = Window.GetWindow(this);
            dialog.Init(row.Id);
            dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, "Erreur bon PDF");
        }
    }


    // =========================================================
    // CONFIRM
    // =========================================================

    private async void Confirm_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        if (!ConfirmAction(
                $"Confirmer la réservation {row.Reference} ?",
                "Confirmation"))
            return;

        try
        {
            await _reservationService.ConfirmAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, "Confirmation impossible");
        }
    }

    // =========================================================
    // CANCEL
    // =========================================================

    private async void Cancel_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (Selected is not { } row)
            return;

        if (!ConfirmAction(
                $"Annuler la réservation {row.Reference} ?",
                "Annulation"))
            return;

        try
        {
            await _reservationService.CancelAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, "Annulation impossible");
        }
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private static bool ConfirmAction(
        string message,
        string title)
    {
        return MessageBox.Show(
            message,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) == MessageBoxResult.Yes;
    }

    private static void ShowError(
        string message,
        string title)
    {
        MessageBox.Show(
            message,
            title,
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    // =========================================================
    // GRID ROW MODEL
    // =========================================================

    public sealed class ReservationRow
    {
        private readonly Reservation _source;

        public ReservationRow(Reservation source)
        {
            _source = source
                ?? throw new ArgumentNullException(nameof(source));
        }

        // RESERVATION

        public int Id => _source.Id;

        public string Reference => _source.Reference;

        public string ClientName =>
            $"{_source.Client?.Prenom} {_source.Client?.Nom}".Trim();

        // STAY

        public DateTime DateArrivee => _source.DateArrivee;

        public DateTime DateDepart => _source.DateDepart;

        public int NombrePersonnes => _source.NombrePersonnes;

        public string Rooms =>
            string.Join(", ",
                _source.Lignes?
                    .Select(line => line.Chambre?.Numero)
                    .Where(number => !string.IsNullOrWhiteSpace(number))
                ?? []);

        // FINANCIAL

        public decimal MontantTotal => _source.MontantTotal;

        public decimal Paid =>
            _source.Paiements?
                .Where(payment =>
                    payment.Statut == StatutPaiement.Valide)
                .Sum(payment => payment.Montant) ?? 0m;

        public decimal Solde =>
            Math.Max(0m, MontantTotal - Paid);

        // STATUS

        public StatutReservation Statut => _source.Statut;
    }
}
