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

public class EmailService(
    IDbContextFactory<HotelDbContext> factory,
    EmailSettings settings,
    ILogger<EmailService> logger) : IEmailService
{
    public async Task<EmailNotification> SendAsync(string to, string subject, string htmlBody,
        int? reservationId = null)
    {
        await using var db = await factory.CreateDbContextAsync();

        var mail = new EmailNotification
        {
            Destinataire = to,
            Sujet = subject,
            Corps = htmlBody,
            ReservationId = reservationId,
            Statut = StatutEmail.EnAttente
        };
        db.Emails.Add(mail);
        await db.SaveChangesAsync();

        await TrySendAsync(mail);
        await db.SaveChangesAsync();
        return mail;
    }

    public async Task SendReservationConfirmationAsync(int reservationId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var r = await db.Reservations.AsNoTracking()
                    .Include(x => x.Client)
                    .FirstOrDefaultAsync(x => x.Id == reservationId)
                ?? throw new InvalidOperationException("Reservation not found.");

        var body = $"""
                    <h2>Reservation confirmed</h2>
                    <p>Hello {r.Client.Prenom} {r.Client.Nom},</p>
                    <p>Your reservation <b>{r.Reference}</b> is registered.</p>
                    <ul>
                      <li>Arrival: {r.DateArrivee:dd/MM/yyyy}</li>
                      <li>Departure: {r.DateDepart:dd/MM/yyyy}</li>
                      <li>Guests: {r.NombrePersonnes}</li>
                      <li>Total: {r.MontantTotal:N2} MAD</li>
                    </ul>
                    """;

        await SendAsync(r.Client.Email, $"Reservation {r.Reference}", body, r.Id);
    }

    public async Task<int> RetryFailedAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var failed = await db.Emails.Where(e => e.Statut == StatutEmail.Echec).ToListAsync();
        foreach (var mail in failed) await TrySendAsync(mail);
        await db.SaveChangesAsync();
        return failed.Count(e => e.Statut == StatutEmail.Envoye);
    }

    // Never throws: a failed email must not break the booking
    private async Task TrySendAsync(EmailNotification mail)
    {
        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.FromName, settings.From));
            message.To.Add(MailboxAddress.Parse(mail.Destinataire));
            message.Subject = mail.Sujet;
            message.Body = new BodyBuilder { HtmlBody = mail.Corps }.ToMessageBody();

            using var smtp = new SmtpClient();
            var security = settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
            await smtp.ConnectAsync(settings.Host, settings.Port, security);
            await smtp.AuthenticateAsync(settings.User, settings.Password);
            await smtp.SendAsync(FormatOptions.Default, message);
            await smtp.DisconnectAsync(true);

            mail.Statut = StatutEmail.Envoye;
            mail.DateEnvoi = DateTime.Now;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Email to {To} failed", mail.Destinataire);
            mail.Statut = StatutEmail.Echec;
        }
    }
}