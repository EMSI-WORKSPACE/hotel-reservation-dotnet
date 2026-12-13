using System.Net;
using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace Hotel.Core.Services;

/// <summary>
/// SMTP implementation and persistent email log. SMTP errors are recorded as failed
/// notifications and never undo a reservation or payment already committed.
/// </summary>
public sealed class EmailService(
    IDbContextFactory<HotelDbContext> factory,
    EmailSettings settings,
    ILogger<EmailService> logger) : IEmailService, IHotelEmailService
{
    // Compatibility overloads preserve the existing IEmailService contract.
    public Task<EmailNotification> SendAsync(string to, string subject, string htmlBody,
        int? reservationId = null) =>
        SendAsync(to, subject, htmlBody, reservationId, CancellationToken.None);

    public async Task<EmailNotification> SendAsync(
        string to, string subject, string htmlBody, int? reservationId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(to))
            throw new ArgumentException("Recipient email is required.", nameof(to));
        if (!MailboxAddress.TryParse(to.Trim(), out _))
            throw new ArgumentException("Recipient email is invalid.", nameof(to));

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var mail = new EmailNotification
        {
            Destinataire = to.Trim(),
            Sujet = subject,
            Corps = htmlBody,
            ReservationId = reservationId,
            Statut = StatutEmail.EnAttente
        };
        db.Emails.Add(mail);
        await db.SaveChangesAsync(cancellationToken);

        await TrySendAsync(mail, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return mail;
    }

    public Task SendReservationConfirmationAsync(int reservationId) =>
        SendReservationConfirmationAsync(reservationId, CancellationToken.None);

    public async Task SendReservationConfirmationAsync(int reservationId,
        CancellationToken cancellationToken)
    {
        try { await SendReservationStatusEmailAsync(reservationId, confirmed: true, cancellationToken); }
        catch (Exception ex) { logger.LogError(ex, "Could not prepare reservation confirmation email for {ReservationId}", reservationId); }
    }

    public async Task SendReservationCancellationAsync(int reservationId,
        CancellationToken cancellationToken = default)
    {
        try { await SendReservationStatusEmailAsync(reservationId, confirmed: false, cancellationToken); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { logger.LogError(ex, "Could not prepare reservation cancellation email for {ReservationId}", reservationId); }
    }

    public async Task SendPaymentReceiptAsync(int reservationId, decimal amount, string paymentMethod,
        CancellationToken cancellationToken = default)
    {
        try
        {
        var reservation = await GetReservationForEmailAsync(reservationId, cancellationToken);
        var client = reservation.Client;
        var name = WebUtility.HtmlEncode($"{client.Prenom} {client.Nom}".Trim());
        var reference = WebUtility.HtmlEncode(reservation.Reference);
        var method = WebUtility.HtmlEncode(paymentMethod);
        var hotel = WebUtility.HtmlEncode(settings.FromName);
        var body = $"""
                    <h2>Confirmation de paiement</h2>
                    <p>Bonjour {name},</p>
                    <p>Nous confirmons la réception de votre paiement pour la réservation <b>{reference}</b>.</p>
                    <p><b>Montant reçu :</b> {amount:N2} MAD<br/><b>Mode de paiement :</b> {method}</p>
                    <p>Merci de votre confiance.<br/>{hotel}</p>
                    """;
        await SendAsync(client.Email, $"Reçu de paiement - {reservation.Reference}", body,
            reservation.Id, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { logger.LogError(ex, "Could not prepare payment receipt email for {ReservationId}", reservationId); }
    }

    public Task<int> RetryFailedAsync() => RetryFailedAsync(CancellationToken.None);

    public async Task<int> RetryFailedAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var failed = await db.Emails
            .Where(e => e.Statut == StatutEmail.Echec)
            .ToListAsync(cancellationToken);
        foreach (var mail in failed)
            await TrySendAsync(mail, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return failed.Count(e => e.Statut == StatutEmail.Envoye);
    }

    private async Task SendReservationStatusEmailAsync(int reservationId, bool confirmed,
        CancellationToken cancellationToken)
    {
        var reservation = await GetReservationForEmailAsync(reservationId, cancellationToken);
        var client = reservation.Client;
        var name = WebUtility.HtmlEncode($"{client.Prenom} {client.Nom}".Trim());
        var reference = WebUtility.HtmlEncode(reservation.Reference);
        var hotel = WebUtility.HtmlEncode(settings.FromName);
        var title = confirmed ? "Réservation confirmée" : "Réservation annulée";
        var intro = confirmed
            ? "Votre réservation a été confirmée."
            : "Votre réservation a été annulée.";
        var body = $"""
                    <h2>{title}</h2>
                    <p>Bonjour {name},</p>
                    <p>{intro}</p>
                    <p><b>Référence :</b> {reference}<br/>
                    <b>Arrivée :</b> {reservation.DateArrivee:dd/MM/yyyy}<br/>
                    <b>Départ :</b> {reservation.DateDepart:dd/MM/yyyy}<br/>
                    <b>Nombre de personnes :</b> {reservation.NombrePersonnes}<br/>
                    <b>Total :</b> {reservation.MontantTotal:N2} MAD</p>
                    <p>Cordialement,<br/>{hotel}</p>
                    """;
        await SendAsync(client.Email, $"{title} - {reservation.Reference}", body,
            reservation.Id, cancellationToken);
    }

    private async Task<Reservation> GetReservationForEmailAsync(int reservationId,
        CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Reservations.AsNoTracking()
                   .Include(r => r.Client)
                   .FirstOrDefaultAsync(r => r.Id == reservationId, cancellationToken)
               ?? throw new InvalidOperationException("Réservation introuvable.");
    }

    private async Task TrySendAsync(EmailNotification mail, CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(settings.Host) || settings.Port <= 0 ||
                string.IsNullOrWhiteSpace(settings.User) || string.IsNullOrWhiteSpace(settings.Password) ||
                string.IsNullOrWhiteSpace(settings.From))
                throw new InvalidOperationException("Configuration SMTP incomplète. Vérifiez les variables SMTP_*.");

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.FromName, settings.From));
            message.To.Add(MailboxAddress.Parse(mail.Destinataire));
            message.Subject = mail.Sujet;
            message.Body = new BodyBuilder { HtmlBody = mail.Corps }.ToMessageBody();

            using var smtp = new SmtpClient();
            var security = settings.Port == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;
            await smtp.ConnectAsync(settings.Host, settings.Port, security, cancellationToken);
            await smtp.AuthenticateAsync(settings.User, settings.Password, cancellationToken);
            await smtp.SendAsync(FormatOptions.Default, message, cancellationToken);
            await smtp.DisconnectAsync(true, cancellationToken);

            mail.Statut = StatutEmail.Envoye;
            mail.DateEnvoi = DateTime.Now;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Email to {To} failed", mail.Destinataire);
            mail.Statut = StatutEmail.Echec;
        }
    }
}
