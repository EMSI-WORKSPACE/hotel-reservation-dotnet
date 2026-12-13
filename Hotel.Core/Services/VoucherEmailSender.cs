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

// Sends the voucher PDF as an attachment, with the same SMTP settings as your EmailService.
public sealed class VoucherEmailSender(
    IDbContextFactory<HotelDbContext> factory,
    EmailSettings settings,
    ILogger<VoucherEmailSender> logger) : IVoucherEmailSender
{
    public async Task SendAsync(
        string toEmail,
        string toName,
        VoucherFile voucher,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
            throw new InvalidOperationException("Ce client n'a pas d'adresse e-mail.");

        if (!MailboxAddress.TryParse(toEmail.Trim(), out var recipient))
            throw new InvalidOperationException($"Adresse e-mail invalide : {toEmail}");

        var subject = $"Votre bon de réservation {voucher.Reference}";
        var html = BuildBody(toName, voucher.Reference);

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.FromName, settings.From));
            message.To.Add(new MailboxAddress(
                string.IsNullOrWhiteSpace(toName) ? null : toName,
                recipient.Address));
            message.Subject = subject;

            var builder = new BodyBuilder { HtmlBody = html };
            builder.Attachments.Add(voucher.FileName, voucher.Content, new ContentType("application", "pdf"));
            message.Body = builder.ToMessageBody();

            using var smtp = new SmtpClient();
            var security = settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
            await smtp.ConnectAsync(settings.Host, settings.Port, security, cancellationToken);
            await smtp.AuthenticateAsync(settings.User, settings.Password, cancellationToken);
            await smtp.SendAsync(FormatOptions.Default, message, cancellationToken);
            await smtp.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Voucher e-mail to {To} failed", toEmail);
            throw new InvalidOperationException(
                "L'e-mail n'a pas pu être envoyé : " + ex.Message, ex);
        }

        // Logged only when it really left, so that EmailService.RetryFailedAsync
        // never re-sends a voucher mail without its PDF.
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        db.Emails.Add(new EmailNotification
        {
            Destinataire = toEmail.Trim(),
            Sujet = subject,
            Corps = html,
            ReservationId = voucher.ReservationId > 0 ? voucher.ReservationId : null,
            Statut = StatutEmail.Envoye,
            DateEnvoi = DateTime.Now
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string BuildBody(string clientName, string reference)
    {
        var name = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(clientName) ? "" : " " + clientName);
        var reservation = WebUtility.HtmlEncode(reference);
        var hotel = WebUtility.HtmlEncode(VoucherSettings.HotelName);

        return $"""
                <h2>Votre bon de réservation</h2>
                <p>Bonjour{name},</p>
                <p>Veuillez trouver en pièce jointe le bon de votre réservation <b>{reservation}</b>.</p>
                <p>Merci de le présenter à la réception (imprimé ou sur téléphone) avec une pièce d'identité.</p>
                <p>Cordialement,<br/>{hotel}</p>
                """;
    }
}