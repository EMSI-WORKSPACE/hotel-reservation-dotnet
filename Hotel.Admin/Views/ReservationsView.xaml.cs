using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Hotel.Admin.Dialogs;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Views;

public partial class ReservationsView : UserControl
{
    private readonly IReservationService _reservationService;

    private bool _loading;

    public ReservationsView(IReservationService reservationService)
    {
        InitializeComponent();

        _reservationService = reservationService
                              ?? throw new ArgumentNullException(nameof(reservationService));

        // Connect the XAML bindings to this UserControl.
        DataContext = this;

        // Populate the status filter.
        StatusCombo.ItemsSource = Enum.GetValues<StatutReservation>();

        // Load reservations when the page opens.
        Loaded += ReservationsView_Loaded;
    }

    public ObservableCollection<ReservationRow> Reservations { get; } = [];

    private StatutReservation? SelectedStatus =>
        StatusCombo.SelectedItem is StatutReservation value ? value : null;

    private ReservationRow? Selected =>
        ReservationsGrid.SelectedItem as ReservationRow;

    private async void ReservationsView_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        Loaded -= ReservationsView_Loaded;

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_loading) return;

        _loading = true;
        LoadingText.Visibility = Visibility.Visible;
        ReservationsGrid.IsEnabled = false;

        try
        {
            var items = await _reservationService.GetReservationsAsync(
                SearchBox.Text,
                SelectedStatus);

            Reservations.Clear();

            foreach (var item in items)
                Reservations.Add(new ReservationRow(item));

            TotalCount.Text = items.Count.ToString();

            PendingCount.Text = items.Count(r =>
                r.Statut == StatutReservation.EnAttente).ToString();

            ConfirmedCount.Text = items.Count(r =>
                r.Statut == StatutReservation.Confirmee).ToString();

            CancelledCount.Text = items.Count(r =>
                r.Statut == StatutReservation.Annulee).ToString();

            UpdateActions();

            if (items.Count == 0)
                TrackingText.Text = "Aucune réservation trouvée.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.ToString(),
                "Erreur de chargement des réservations",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            LoadingText.Visibility = Visibility.Collapsed;
            ReservationsGrid.IsEnabled = true;
            _loading = false;
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private async void StatusCombo_SelectionChanged(
        object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded)
            await LoadAsync();
    }

    private async void SearchBox_TextChanged(
        object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
            await LoadAsync();
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ReservationCreateDialog(_reservationService)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true)
        {
            await LoadAsync();

            MessageBox.Show(
                $"Réservation {dialog.CreatedReservation?.Reference} créée avec succès.",
                "Réservation créée",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void ReservationsGrid_SelectionChanged(
        object sender, SelectionChangedEventArgs e)
    {
        var row = Selected;

        if (row is null)
            TrackingText.Text =
                "Sélectionnez une réservation pour afficher son suivi.";
        else
            TrackingText.Text =
                $"{row.Reference}  •  {row.Statut}  •  " +
                $"{row.DateArrivee:dd/MM/yyyy} → {row.DateDepart:dd/MM/yyyy}  •  " +
                $"{row.Rooms}  •  Payé : {row.Paid:N2} MAD / " +
                $"Reste : {row.Solde:N2} MAD";

        UpdateActions();
    }

    private void UpdateActions()
    {
        var row = Selected;

        // QR is available for every selected reservation.
        QrButton.IsEnabled = row is not null;

        ConfirmButton.IsEnabled =
            row?.Statut == StatutReservation.EnAttente;

        CancelButton.IsEnabled =
            row is not null &&
            row.Statut is not (
                StatutReservation.Annulee or
                StatutReservation.Terminee);
    }

    // -------------------------------------------------------
    // SHOW RESERVATION QR CODE
    // -------------------------------------------------------

    private void Qr_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row)
        {
            MessageBox.Show(
                "Veuillez sélectionner une réservation.",
                "QR Code",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            return;
        }

        try
        {
            var dialog =
                App.Services.GetRequiredService<ReservationQrDialog>();

            dialog.Owner = Window.GetWindow(this);

            // Pass the selected reservation database ID.
            dialog.Init(row.Id);

            dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Erreur QR Code",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    // -------------------------------------------------------
    // CONFIRM RESERVATION
    // -------------------------------------------------------

    private async void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;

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

    // -------------------------------------------------------
    // CANCEL RESERVATION
    // -------------------------------------------------------

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;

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

    // -------------------------------------------------------
    // RESERVATION GRID ROW
    // -------------------------------------------------------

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

        public decimal Solde => _source.MontantTotal - Paid;

        public string Rooms =>
            string.Join(", ",
                _source.Lignes
                    .Select(l => l.Chambre?.Numero)
                    .Where(n => n is not null));
    }
}