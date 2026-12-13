
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Admin.Dialogs;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin.Views;

public partial class PaiementsView : UserControl
{
    private readonly IReservationService _reservationService;

    private readonly ObservableCollection<ReservationRow> _rows = [];

    private List<Reservation> _reservations = [];
    private Reservation? _selectedReservation;
    private bool _isLoading;

    public PaiementsView(IReservationService reservationService)
    {
        InitializeComponent();

        _reservationService = reservationService
            ?? throw new ArgumentNullException(nameof(reservationService));

        ReservationsGrid.ItemsSource = _rows;
       PaymentsGrid.ItemsSource = new List<PaymentRow>();
    }

    // =====================================================
    // LIFECYCLE
    // =====================================================

    private async void PaiementsView_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        Loaded -= PaiementsView_Loaded;
        await LoadReservationsAsync();
    }

    // =====================================================
    // LOAD
    // =====================================================

    private async Task LoadReservationsAsync()
    {
        if (_isLoading)
            return;

        var selectedId = _selectedReservation?.Id;

        try
        {
            _isLoading = true;
            SetBusy(true);

            _reservations =
                await _reservationService.GetReservationsAsync();

            ApplyStatusFilter();
            UpdateKpis();

            if (selectedId.HasValue)
                SelectReservation(selectedId.Value);
            else
                ClearSelection();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _isLoading = false;
            SetBusy(false);
        }
    }

    // =====================================================
    // STATUS FILTER
    // =====================================================

    private void ApplyStatusFilter()
    {
        var selectedStatus =
            (PaymentStatusFilter.SelectedItem as ComboBoxItem)?.Tag?.ToString()
            ?? "Tous";

        var filtered = _reservations
            .Where(r =>
            {
                var paid = GetPaid(r);
                var remaining = GetRemaining(r);

                var status = remaining <= 0m
                    ? "Payé"
                    : paid > 0m
                        ? "Partiel"
                        : "Impayé";

                return selectedStatus == "Tous" || status == selectedStatus;
            })
            .ToList();

        _rows.Clear();

        foreach (var reservation in filtered)
            _rows.Add(new ReservationRow(reservation));

        ReservationCountText.Text = $"{_rows.Count} réservation(s)";

        if (_selectedReservation is not null &&
            !_rows.Any(x => x.ReservationId == _selectedReservation.Id))
        {
            ClearSelection();
        }
    }

    private void PaymentStatusFilter_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isLoading)
            return;

        var selectedId = _selectedReservation?.Id;

        ApplyStatusFilter();

        if (selectedId.HasValue)
            SelectReservation(selectedId.Value);
    }

    private async void Refresh_Click(
        object sender,
        RoutedEventArgs e)
    {
        await LoadReservationsAsync();
    }

    // =====================================================
    // SELECTION
    // =====================================================

    private void ReservationsGrid_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (ReservationsGrid.SelectedItem is not ReservationRow row)
        {
            ClearSelection();
            return;
        }

        SelectReservation(row.ReservationId);
    }

    private void SelectReservation(int reservationId)
    {
        var reservation =
            _reservations.FirstOrDefault(r => r.Id == reservationId);

        if (reservation is null)
        {
            ClearSelection();
            return;
        }

        _selectedReservation = reservation;

        SelectedReservationText.Text =
            $"{reservation.Reference} • " +
            $"{reservation.Client?.Prenom} {reservation.Client?.Nom}".Trim();

        RefreshPaymentHistory();

        NewPaymentButton.IsEnabled =
            !_isLoading && GetRemaining(reservation) > 0;
    }

    // =====================================================
    // PAYMENT HISTORY
    // =====================================================

    private void RefreshPaymentHistory()
    {
        if (_selectedReservation is null)
        {
            ResetHistory();
            return;
        }

        var reservation = _selectedReservation;

        var payments = (reservation.Paiements ?? [])
            .OrderByDescending(p => p.DatePaiement)
            .Select(p => new PaymentRow(p))
            .ToList();

        PaymentsGrid.ItemsSource = payments;

        PaymentHistoryCountText.Text = $"{payments.Count} paiement(s)";

        EmptyHistoryText.Visibility = payments.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;

        HistoryTotalText.Text = Money(reservation.MontantTotal);
        HistoryDiscountText.Text = FormatDiscount(reservation);
        HistoryPaidText.Text = Money(GetPaid(reservation));
        HistoryRemainingText.Text = Money(GetRemaining(reservation));
    }

    private void ResetHistory()
    {
        PaymentsGrid.ItemsSource = new List<PaymentRow>();

        PaymentHistoryCountText.Text = "0 paiement(s)";
        EmptyHistoryText.Visibility = Visibility.Collapsed;

        HistoryTotalText.Text = "-";
        HistoryDiscountText.Text = "-";
        HistoryPaidText.Text = "-";
        HistoryRemainingText.Text = "-";
    }

    // =====================================================
    // NEW PAYMENT
    // =====================================================

    private async void NewPayment_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_selectedReservation is null)
        {
            ShowError(
                "Sélectionnez une réservation avant d'enregistrer un paiement.");

            return;
        }

        if (GetRemaining(_selectedReservation) <= 0)
        {
            ShowError(
                "Cette réservation est déjà entièrement payée.");

            return;
        }

        try
        {
            SetBusy(true);

            var paymentDialog =
                App.Services.GetRequiredService<PaymentDialog>();

            paymentDialog.Init(_selectedReservation.Id);
            paymentDialog.Owner = Window.GetWindow(this);

            if (paymentDialog.ShowDialog() == true)
            {
                await LoadReservationsAsync();

                ShowSuccess(
                    "Paiement enregistré avec succès.");
            }
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // =====================================================
    // KPI
    // =====================================================

    private void UpdateKpis()
    {
        var collected = _reservations.Sum(GetPaid);
        var outstanding = _reservations.Sum(GetRemaining);

        var partial = _reservations.Count(r =>
        {
            var paid = GetPaid(r);
            var remaining = GetRemaining(r);

            return paid > 0 && remaining > 0;
        });

        TotalCollectedText.Text = Money(collected);
        OutstandingText.Text = Money(outstanding);

        PartialCountText.Text =
            partial.ToString(CultureInfo.CurrentCulture);
    }

    // =====================================================
    // FINANCIAL CALCULATIONS
    // =====================================================

    private static decimal GetPaid(Reservation reservation)
    {
        return (reservation.Paiements ?? [])
            .Where(p => p.Statut == StatutPaiement.Valide)
            .Sum(p => p.Montant);
    }

    private static decimal GetRemaining(Reservation reservation)
    {
        return Math.Max(
            0m,
            reservation.MontantTotal - GetPaid(reservation));
    }

    // =====================================================
    // CLEAR SELECTION
    // =====================================================

    private void ClearSelection()
    {
        _selectedReservation = null;

        SelectedReservationText.Text =
            "Sélectionnez une réservation pour afficher ses paiements.";

        ResetHistory();

        NewPaymentButton.IsEnabled = false;
    }

    // =====================================================
    // BUSY STATE
    // =====================================================

    private void SetBusy(bool busy)
    {
        Mouse.OverrideCursor = busy ? Cursors.Wait : null;

        ReservationsGrid.IsEnabled = !busy;

        NewPaymentButton.IsEnabled =
            !busy &&
            _selectedReservation is not null &&
            GetRemaining(_selectedReservation) > 0;
    }

    // =====================================================
    // MESSAGES
    // =====================================================

    private static void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Gestion des paiements",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static void ShowSuccess(string message)
    {
        MessageBox.Show(
            message,
            "Paiement enregistré",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    // =====================================================
    // FORMATTING
    // =====================================================

    private static string Money(decimal value)
    {
        return $"{value:N2} MAD";
    }

    private static string FormatDiscount(Reservation reservation)
    {
        if (reservation.TypeRemise == DiscountKind.None ||
            reservation.MontantRemise <= 0m)
        {
            return "Aucune";
        }

        return reservation.TypeRemise switch
        {
            DiscountKind.Percentage =>
                $"{reservation.ValeurRemise:N2}% ({Money(reservation.MontantRemise)})",

            DiscountKind.FixedAmount =>
                Money(reservation.MontantRemise),

            _ => "Aucune"
        };
    }

    // =====================================================
    // RESERVATION ROW
    // =====================================================

    private sealed class ReservationRow
    {
        public int ReservationId { get; }

        public string Reference { get; }

        public string ClientName { get; }

        public string TotalText { get; }

        public string PaidText { get; }

        public string RemainingText { get; }

        public string PaymentState { get; }

        public string PaymentStateBackground { get; }

        public string PaymentStateForeground { get; }

        public ReservationRow(Reservation reservation)
        {
            ReservationId = reservation.Id;

            Reference = reservation.Reference;

            ClientName =
                $"{reservation.Client?.Prenom} {reservation.Client?.Nom}".Trim();

            var paid = GetPaid(reservation);
            var remaining = GetRemaining(reservation);

            TotalText = Money(reservation.MontantTotal);
            PaidText = Money(paid);
            RemainingText = Money(remaining);

            PaymentState = remaining <= 0
                ? "Payé"
                : paid > 0
                    ? "Partiel"
                    : "Impayé";

            (PaymentStateBackground, PaymentStateForeground) = PaymentState switch
            {
                "Payé" => ("#DCFCE7", "#166534"),
                "Partiel" => ("#FEF3C7", "#92400E"),
                _ => ("#FEE2E2", "#991B1B")
            };
        }
    }

    // =====================================================
    // PAYMENT HISTORY ROW
    // =====================================================

    private sealed class PaymentRow
    {
        public string DateText { get; }

        public string AmountText { get; }

        public string ModeText { get; }

        public string StatusText { get; }

        public string StatusBackground { get; }

        public string StatusForeground { get; }

        public PaymentRow(Paiement payment)
        {
            DateText =
                payment.DatePaiement.ToString("dd/MM/yyyy HH:mm");

            AmountText = Money(payment.Montant);

            ModeText = payment.Mode switch
            {
                ModePaiement.Especes => "Espèces",
                ModePaiement.Carte => "Carte",
                ModePaiement.Virement => "Virement",
                _ => payment.Mode.ToString()
            };

            StatusText = payment.Statut switch
            {
                StatutPaiement.Valide => "Validé",
                StatutPaiement.EnAttente => "En attente",
                StatutPaiement.Rembourse => "Remboursé",
                _ => payment.Statut.ToString()
            };

            (StatusBackground, StatusForeground) = payment.Statut switch
            {
                StatutPaiement.Valide => ("#DCFCE7", "#166534"),
                StatutPaiement.EnAttente => ("#FEF3C7", "#92400E"),
                _ => ("#E5E7EB", "#374151")
            };
        }
    }
}
