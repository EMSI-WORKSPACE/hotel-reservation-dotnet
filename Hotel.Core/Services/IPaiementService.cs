using Hotel.Core.Enums;

namespace Hotel.Core.Services;

public interface IPaiementService
{
    Task<PaymentDetails> GetDetailsAsync(int reservationId, CancellationToken cancellationToken = default);

    Task<PaymentResult> EnregistrerAsync(
        int reservationId,
        decimal montant,
        ModePaiement mode,
        StatutPaiement statut,
        DiscountKind discountKind,
        decimal discountValue,
        CancellationToken cancellationToken = default);
}

public enum DiscountKind
{
    None,
    Percentage,
    FixedAmount
}

public sealed record PaymentDetails(
    int ReservationId,
    string Reference,
    string ClientName,
    DateTime DateArrivee,
    DateTime DateDepart,
    int Nights,
    decimal ReservationAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    bool HasPayments,
    bool TariffApplied);

public sealed record PaymentResult(
    decimal ReservationAmount,
    decimal DiscountAmount,
    decimal FinalAmount,
    decimal PaidAmount,
    decimal RemainingAmount);
