using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Hotel.Core.Enums;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;

public partial class PaymentDialog : Window
{
    private readonly IPaiementService _paymentService;
    private int _reservationId;
    private PaymentDetails? _details;
    private bool _initializing;
    private bool _isSaving;
    private bool _discountInputValid = true;
    private decimal _discountAmount;
    private decimal _finalAmount;
    private decimal _remainingAmount;

    private static readonly CultureInfo InputCulture = CultureInfo.InvariantCulture;

    public PaymentDialog(IPaiementService paymentService)
    {
        InitializeComponent();

        _paymentService = paymentService
            ?? throw new ArgumentNullException(nameof(paymentService));

        var workArea = SystemParameters.WorkArea;
        Height = workArea.Height * 0.90;
        Width = Math.Min(760, workArea.Width * 0.90);
        MaxHeight = workArea.Height * 0.90;
        MaxWidth = workArea.Width * 0.90;

        PaymentModeCombo.ItemsSource = Enum.GetValues<ModePaiement>();
        PaymentModeCombo.SelectedItem = ModePaiement.Especes;

        PaymentStatusCombo.ItemsSource = new[]
        {
            StatutPaiement.Valide,
            StatutPaiement.EnAttente
        };
        PaymentStatusCombo.SelectedItem = StatutPaiement.Valide;

        SaveButton.IsEnabled = false;
    }

    public void Init(int reservationId)
    {
        if (reservationId <= 0)
            throw new ArgumentOutOfRangeException(nameof(reservationId));

        _reservationId = reservationId;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_reservationId <= 0)
        {
            ShowError("Identifiant de réservation invalide.");
            return;
        }

        _initializing = true;
        SaveButton.IsEnabled = false;

        try
        {
            _details = await _paymentService.GetDetailsAsync(_reservationId);

            if (_details is null)
                throw new InvalidOperationException(
                    "Les informations de réservation sont introuvables.");

            ReservationSubtitle.Text =
                $"{_details.Reference}  •  {_details.ClientName}  •  " +
                $"{_details.DateArrivee:dd/MM/yyyy} au {_details.DateDepart:dd/MM/yyyy} " +
                $"({_details.Nights} nuit(s))";

            ReservationAmountText.Text = Money(_details.ReservationAmount);
            PaidAmountText.Text = Money(_details.PaidAmount);

            TariffInfoText.Text = _details.TariffApplied
                ? "Tarif spécial appliqué automatiquement selon le type de chambre et les dates du séjour."
                : "Aucun tarif spécial applicable. Le prix enregistré sur les lignes de réservation est utilisé.";

            ConfigureDiscountAvailability();

            _finalAmount = _details.ReservationAmount;
            _remainingAmount = Math.Max(0m,
                _details.ReservationAmount - _details.PaidAmount);

            PaymentAmountBox.Text = _remainingAmount.ToString("0.00", InputCulture);
            UpdatePreview(updatePaymentInput: false);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _initializing = false;
            UpdateSaveButtonState();
        }
    }

    private void ConfigureDiscountAvailability()
    {
        if (_details is null)
            return;

        bool canEditDiscount = !_details.HasPayments;

        DiscountTypeCombo.IsEnabled = canEditDiscount;
        DiscountValueBox.IsEnabled = false;

        if (!canEditDiscount)
        {
            DiscountTypeCombo.SelectedIndex = 0;
            DiscountValueBox.Text = "0";
            DiscountInfoText.Text =
                "La remise est verrouillée car un paiement existe déjà pour cette réservation.";
        }
        else
        {
            DiscountInfoText.Text =
                "Choisissez une remise en pourcentage ou un montant fixe. " +
                "La remise sera enregistrée dans le total de la réservation.";
        }
    }

    private void DiscountType_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_initializing || _details is null)
            return;

        bool canEditDiscount = !_details.HasPayments;
        DiscountValueBox.IsEnabled =
            canEditDiscount && SelectedDiscountKind() != DiscountKind.None;

        if (SelectedDiscountKind() == DiscountKind.None)
            DiscountValueBox.Text = "0";

        UpdatePreview(updatePaymentInput: true);
    }

    private void DiscountValue_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing || _details is null)
            return;

        UpdatePreview(updatePaymentInput: true);
    }

    private void UpdatePreview(bool updatePaymentInput)
    {
        if (_details is null)
            return;

        ErrorText.Text = string.Empty;

        DiscountKind kind = SelectedDiscountKind();
        decimal value = 0m;

        if (kind != DiscountKind.None &&
            !decimal.TryParse(
                DiscountValueBox.Text,
                NumberStyles.Number,
                InputCulture,
                out value))
        {
            SetInvalidPreview("Saisissez une valeur de remise valide.");
            return;
        }

        if (value < 0m)
        {
            SetInvalidPreview("La valeur de la remise ne peut pas être négative.");
            return;
        }

        if (kind == DiscountKind.Percentage && value > 100m)
        {
            SetInvalidPreview("Le pourcentage de remise doit être compris entre 0 et 100.");
            return;
        }

        _discountAmount = kind switch
        {
            DiscountKind.Percentage => decimal.Round(
                _details.ReservationAmount * value / 100m, 2,
                MidpointRounding.AwayFromZero),
            DiscountKind.FixedAmount => value,
            _ => 0m
        };

        if (_discountAmount > _details.ReservationAmount)
        {
            SetInvalidPreview("La remise ne peut pas dépasser le montant de la réservation.");
            return;
        }

        _discountInputValid = true;
        _finalAmount = _details.ReservationAmount - _discountAmount;
        _remainingAmount = Math.Max(0m, _finalAmount - _details.PaidAmount);

        DiscountAmountText.Text = Money(_discountAmount);
        FinalTotalText.Text = $"Total après remise : {Money(_finalAmount)}";
        RemainingAmountText.Text = Money(_remainingAmount);

        if (updatePaymentInput)
        {
            PaymentAmountBox.Text = _remainingAmount.ToString("0.00", InputCulture);
        }

        UpdateSaveButtonState();
    }

    private void SetInvalidPreview(string message)
    {
        _discountInputValid = false;
        _discountAmount = 0m;
        _finalAmount = _details?.ReservationAmount ?? 0m;
        _remainingAmount = Math.Max(0m,
            _finalAmount - (_details?.PaidAmount ?? 0m));

        DiscountAmountText.Text = message;
        FinalTotalText.Text = $"Total après remise : {Money(_finalAmount)}";
        RemainingAmountText.Text = Money(_remainingAmount);
        UpdateSaveButtonState();
    }

    private DiscountKind SelectedDiscountKind()
    {
        if (DiscountTypeCombo.SelectedItem is not ComboBoxItem item ||
            item.Tag is not string tag)
        {
            return DiscountKind.None;
        }

        return tag switch
        {
            "Percentage" => DiscountKind.Percentage,
            "FixedAmount" => DiscountKind.FixedAmount,
            _ => DiscountKind.None
        };
    }

    private void UpdateSaveButtonState()
    {
        if (_isSaving || _details is null)
        {
            SaveButton.IsEnabled = false;
            return;
        }

        bool validAmount = decimal.TryParse(
            PaymentAmountBox.Text,
            NumberStyles.Number,
            InputCulture,
            out decimal paymentAmount);

        SaveButton.IsEnabled =
            _discountInputValid &&
            validAmount &&
            paymentAmount > 0m &&
            paymentAmount <= _remainingAmount &&
            _remainingAmount > 0m &&
            PaymentModeCombo.SelectedItem is ModePaiement &&
            PaymentStatusCombo.SelectedItem is StatutPaiement;
    }

    private void PaymentAmount_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_initializing)
            UpdateSaveButtonState();
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_isSaving)
            return;

        ErrorText.Text = string.Empty;

        try
        {
            if (_details is null)
                throw new InvalidOperationException(
                    "Les informations de réservation ne sont pas chargées.");

            if (!decimal.TryParse(
                    PaymentAmountBox.Text,
                    NumberStyles.Number,
                    InputCulture,
                    out decimal amount))
            {
                throw new InvalidOperationException(
                    "Saisissez un montant de paiement valide.");
            }

            if (amount <= 0m)
                throw new InvalidOperationException(
                    "Le montant du paiement doit être supérieur à zéro.");

            if (amount > _remainingAmount)
                throw new InvalidOperationException(
                    $"Le montant dépasse le solde restant ({Money(_remainingAmount)}). ");

            if (PaymentModeCombo.SelectedItem is not ModePaiement mode)
                throw new InvalidOperationException(
                    "Sélectionnez un mode de paiement.");

            if (PaymentStatusCombo.SelectedItem is not StatutPaiement status)
                throw new InvalidOperationException(
                    "Sélectionnez un statut de paiement.");

            DiscountKind kind = _details.HasPayments
                ? DiscountKind.None
                : SelectedDiscountKind();

            decimal discountValue = 0m;

            if (kind != DiscountKind.None &&
                !decimal.TryParse(
                    DiscountValueBox.Text,
                    NumberStyles.Number,
                    InputCulture,
                    out discountValue))
            {
                throw new InvalidOperationException(
                    "Saisissez une valeur de remise valide.");
            }

            if (kind == DiscountKind.None)
                discountValue = 0m;

            _isSaving = true;
            SaveButton.IsEnabled = false;

            var result = await _paymentService.EnregistrerAsync(
                _reservationId,
                amount,
                mode,
                status,
                kind,
                discountValue);

            MessageBox.Show(
                this,
                $"Paiement enregistré.\n\n" +
                $"Total réservation : {Money(result.FinalAmount)}\n" +
                $"Remise : {Money(result.DiscountAmount)}\n" +
                $"Payé : {Money(result.PaidAmount)}\n" +
                $"Reste : {Money(result.RemainingAmount)}",
                "Paiement enregistré",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            DialogResult = true;
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _isSaving = false;
            UpdateSaveButtonState();
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
    }

    private static string Money(decimal amount)
    {
        return $"{amount:N2} MAD";
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
