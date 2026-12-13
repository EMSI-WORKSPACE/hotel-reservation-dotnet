using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

/// <summary>
/// Payment operations for the WPF administration application.
/// Only validated payments lock the reservation price and commercial discount.
/// Pending payments are not considered money received.
/// </summary>
public sealed class PaiementService : IPaiementService
{
    private readonly IDbContextFactory<HotelDbContext> _contextFactory;
    private readonly IHotelEmailService? _emailService;

    public PaiementService(
        IDbContextFactory<HotelDbContext> contextFactory,
        IHotelEmailService? emailService = null)
    {
        _contextFactory = contextFactory
            ?? throw new ArgumentNullException(nameof(contextFactory));
        _emailService = emailService;
    }

    public async Task<PaymentDetails> GetDetailsAsync(
        int reservationId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        var reservation = await db.Reservations
            .AsNoTracking()
            .Include(r => r.Client)
            .Include(r => r.Lignes)
                .ThenInclude(l => l.Chambre)
                    .ThenInclude(c => c.TypeChambre)
            .Include(r => r.Paiements)
            .FirstOrDefaultAsync(
                r => r.Id == reservationId,
                cancellationToken)
            ?? throw new InvalidOperationException("Réservation introuvable.");

        // Only validated payments mean that money has actually been received.
        var paid = reservation.Paiements
            .Where(p => p.Statut == StatutPaiement.Valide)
            .Sum(p => p.Montant);

        var hasValidatedPayments = reservation.Paiements
            .Any(p => p.Statut == StatutPaiement.Valide);

        // Once a validated payment exists, keep the committed total stable.
        // Pending payments do not lock the price or the discount.
        var amount = reservation.MontantAvantRemise > 0m
            ? reservation.MontantAvantRemise
            : reservation.MontantTotal;

        var tariffApplied = false;

        if (!hasValidatedPayments)
        {
            amount = await CalculateReservationAmountAsync(
                db,
                reservation,
                cancellationToken,
                tariffAppliedCallback: () => tariffApplied = true);
        }

        var remaining = Math.Max(0m, reservation.MontantTotal - paid);

        // Before the first validated payment, the dialog previews the
        // undiscounted amount. The discount is applied when saving.
        if (!hasValidatedPayments)
            remaining = Math.Max(0m, amount - paid);

        var clientName = reservation.Client is null
            ? "Client non disponible"
            : $"{reservation.Client.Prenom} {reservation.Client.Nom}".Trim();

        return new PaymentDetails(
            reservation.Id,
            reservation.Reference,
            clientName,
            reservation.DateArrivee,
            reservation.DateDepart,
            (reservation.DateDepart.Date - reservation.DateArrivee.Date).Days,
            amount,
            paid,
            remaining,
            hasValidatedPayments,
            tariffApplied);
    }

    public async Task<PaymentResult> EnregistrerAsync(
        int reservationId,
        decimal montant,
        ModePaiement mode,
        StatutPaiement statut,
        DiscountKind discountKind,
        decimal discountValue,
        CancellationToken cancellationToken = default)
    {
        montant = decimal.Round(montant, 2, MidpointRounding.AwayFromZero);

        if (montant <= 0m)
            throw new InvalidOperationException(
                "Le montant du paiement doit être supérieur à zéro.");

        if (discountValue < 0m)
            throw new InvalidOperationException("La remise ne peut pas être négative.");

        await using var db =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        var reservation = await db.Reservations
            .Include(r => r.Paiements)
            .Include(r => r.Lignes)
                .ThenInclude(l => l.Chambre)
            .FirstOrDefaultAsync(
                r => r.Id == reservationId,
                cancellationToken)
            ?? throw new InvalidOperationException("Réservation introuvable.");

        // A pending payment is not money received and must not lock the discount.
        var hasValidatedPayments = reservation.Paiements
            .Any(p => p.Statut == StatutPaiement.Valide);

        var paid = reservation.Paiements
            .Where(p => p.Statut == StatutPaiement.Valide)
            .Sum(p => p.Montant);

        decimal reservationAmount;
        decimal discountAmount;

        if (!hasValidatedPayments)
        {
            reservationAmount = await CalculateReservationAmountAsync(
                db,
                reservation,
                cancellationToken);

            discountAmount = CalculateDiscount(
                reservationAmount,
                discountKind,
                discountValue);

            var finalAmount = decimal.Round(
                reservationAmount - discountAmount,
                2,
                MidpointRounding.AwayFromZero);

            // Persist the complete commercial discount information.
            reservation.MontantAvantRemise = reservationAmount;
            reservation.TypeRemise = discountKind;
            reservation.ValeurRemise = discountKind == DiscountKind.None
                ? 0m
                : discountValue;
            reservation.MontantRemise = discountAmount;
            reservation.MontantTotal = finalAmount;
        }
        else
        {
            if (discountKind != DiscountKind.None || discountValue != 0m)
            {
                throw new InvalidOperationException(
                    "La remise ne peut plus être modifiée après un paiement validé.");
            }

            reservationAmount = reservation.MontantAvantRemise > 0m
                ? reservation.MontantAvantRemise
                : reservation.MontantTotal;

            discountAmount = reservation.MontantRemise;
        }

        var finalReservationAmount = reservation.MontantTotal;
        var remaining = decimal.Round(
            finalReservationAmount - paid,
            2,
            MidpointRounding.AwayFromZero);

        if (remaining <= 0m)
        {
            throw new InvalidOperationException(
                "Cette réservation est déjà entièrement payée.");
        }

        if (montant > remaining)
        {
            throw new InvalidOperationException(
                $"Le paiement ne peut pas dépasser le solde restant ({remaining:N2} MAD).");
        }

        db.Paiements.Add(new Paiement
        {
            ReservationId = reservation.Id,
            Montant = montant,
            DatePaiement = DateTime.Now,
            Mode = mode,
            Statut = statut
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Send a receipt only after a validated payment has been committed.
        // The email service records SMTP failures without rolling back the payment.
        if (statut == StatutPaiement.Valide && _emailService is not null)
        {
            await _emailService.SendPaymentReceiptAsync(
                reservationId,
                montant,
                mode.ToString(),
                cancellationToken);
        }

        var newPaid = paid + (statut == StatutPaiement.Valide ? montant : 0m);

        return new PaymentResult(
            reservationAmount,
            discountAmount,
            finalReservationAmount,
            newPaid,
            Math.Max(0m, finalReservationAmount - newPaid));
    }

    private static decimal CalculateDiscount(
        decimal reservationAmount,
        DiscountKind discountKind,
        decimal discountValue)
    {
        if (discountValue < 0m)
            throw new InvalidOperationException("La remise ne peut pas être négative.");

        var discountAmount = discountKind switch
        {
            DiscountKind.None => 0m,

            DiscountKind.Percentage when discountValue <= 100m =>
                decimal.Round(
                    reservationAmount * discountValue / 100m,
                    2,
                    MidpointRounding.AwayFromZero),

            DiscountKind.Percentage =>
                throw new InvalidOperationException(
                    "La remise en pourcentage doit être comprise entre 0 et 100."),

            DiscountKind.FixedAmount =>
                decimal.Round(
                    discountValue,
                    2,
                    MidpointRounding.AwayFromZero),

            _ => throw new InvalidOperationException("Type de remise invalide.")
        };

        if (discountAmount > reservationAmount)
        {
            throw new InvalidOperationException(
                "La remise ne peut pas dépasser le montant de la réservation.");
        }

        return discountAmount;
    }

    private static async Task<decimal> CalculateReservationAmountAsync(
        HotelDbContext db,
        Reservation reservation,
        CancellationToken cancellationToken,
        Action? tariffAppliedCallback = null)
    {
        var nights =
            (reservation.DateDepart.Date - reservation.DateArrivee.Date).Days;

        if (nights <= 0)
            throw new InvalidOperationException(
                "Les dates de la réservation sont invalides.");

        if (reservation.Lignes.Count == 0)
            return reservation.MontantAvantRemise > 0m
                ? reservation.MontantAvantRemise
                : reservation.MontantTotal;

        var typeIds = reservation.Lignes
            .Where(line => line.Chambre is not null)
            .Select(line => line.Chambre!.TypeChambreId)
            .Distinct()
            .ToList();

        var tariffs = await db.Tarifs
            .AsNoTracking()
            .Where(t =>
                typeIds.Contains(t.TypeChambreId) &&
                t.DateDebut.Date < reservation.DateDepart.Date &&
                t.DateFin.Date >= reservation.DateArrivee.Date)
            .ToListAsync(cancellationToken);

        decimal calculated = 0m;

        foreach (var line in reservation.Lignes)
        {
            for (var day = reservation.DateArrivee.Date;
                 day < reservation.DateDepart.Date;
                 day = day.AddDays(1))
            {
                var tariff = line.Chambre is null
                    ? null
                    : tariffs
                        .Where(t =>
                            t.TypeChambreId == line.Chambre.TypeChambreId &&
                            t.DateDebut.Date <= day &&
                            t.DateFin.Date >= day)
                        .OrderByDescending(t => t.DateDebut)
                        .ThenByDescending(t => t.Id)
                        .FirstOrDefault();

                if (tariff is not null)
                    tariffAppliedCallback?.Invoke();

                calculated += tariff?.PrixParNuit ?? line.PrixParNuit;
            }
        }

        return decimal.Round(
            calculated,
            2,
            MidpointRounding.AwayFromZero);
    }
}
