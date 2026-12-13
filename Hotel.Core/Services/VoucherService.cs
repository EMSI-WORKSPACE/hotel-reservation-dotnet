using System.Globalization;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Hotel.Core.Services;

/// <summary>
/// Hotel details printed on the voucher. Each value can be set in the .env file
/// (HOTEL_NAME, HOTEL_ADDRESS, HOTEL_PHONE, HOTEL_EMAIL, HOTEL_CHECKIN, HOTEL_CHECKOUT)
/// or simply edited here.
/// </summary>
public static class VoucherSettings
{
    public static string HotelName => Env("HOTEL_NAME", "Hôtel");
    public static string Address => Env("HOTEL_ADDRESS", "Adresse de l'hôtel");
    public static string Phone => Env("HOTEL_PHONE", "+212 5 00 00 00 00");
    public static string Email => Env("HOTEL_EMAIL", "contact@hotel.example");
    public static string CheckIn => Env("HOTEL_CHECKIN", "14h00");
    public static string CheckOut => Env("HOTEL_CHECKOUT", "12h00");

    public const string Policy =
        "Merci de présenter ce bon et une pièce d'identité à la réception. " +
        "Toute annulation doit être signalée à l'hôtel avant la date d'arrivée.";

    private static string Env(string key, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(key);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}

public sealed class VoucherService : IVoucherService
{
    private const string Ink = "#172B4D";
    private const string Muted = "#718096";
    private const string Line = "#E7ECF3";
    private const string Soft = "#F4F6FA";
    private const string Blue = "#2457C5";
    private const string Green = "#16845B";
    private const string Amber = "#D97706";
    private const string Red = "#B91C1C";

    // Space as thousands separator and comma as decimal separator: 1 200,00 MAD
    // (a normal space, because the narrow no-break space of fr-FR is missing in some fonts)
    private static readonly NumberFormatInfo MoneyFormat = new()
    {
        NumberGroupSeparator = " ",
        NumberDecimalSeparator = ","
    };

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly IReservationService _reservations;

    static VoucherService()
    {
        // Free for students, individuals and companies under 1M USD revenue
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public VoucherService(IReservationService reservations)
    {
        _reservations = reservations ?? throw new ArgumentNullException(nameof(reservations));
    }

    public async Task<VoucherFile> GenerateAsync(
        int reservationId,
        CancellationToken cancellationToken = default)
    {
        var reservation = await _reservations.GetWithDetailsAsync(reservationId, cancellationToken)
            ?? throw new InvalidOperationException("Réservation introuvable.");

        // PDF generation is CPU work: keep it off the UI thread
        var bytes = await Task.Run(() => BuildPdf(reservation), cancellationToken);

        var clientName = $"{reservation.Client?.Prenom} {reservation.Client?.Nom}".Trim();
        var email = reservation.Client?.Email;

        return new VoucherFile(
            $"Bon-reservation-{SafeFileName(reservation.Reference)}.pdf",
            bytes,
            reservation.Reference,
            clientName,
            string.IsNullOrWhiteSpace(email) ? null : email,
            reservation.Id);
    }

    // =======================================================
    // PDF
    // =======================================================
    private static byte[] BuildPdf(Reservation r)
    {
        var nights = Math.Max(0, (r.DateDepart.Date - r.DateArrivee.Date).Days);

        var validPayments = r.Paiements
            .Where(p => p.Statut == StatutPaiement.Valide)
            .OrderBy(p => p.DatePaiement)
            .ToList();

        var paid = validPayments.Sum(p => p.Montant);
        var remaining = Math.Max(0m, r.MontantTotal - paid);
        var qrPng = BuildQrPng(ReservationQr.BuildPayload(r));

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(t => t.FontFamily("Lato").FontSize(10).FontColor(Ink));

                page.Header().Element(c => ComposeHeader(c, r));

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(14);

                    col.Item().Row(row =>
                    {
                        row.Spacing(14);
                        row.RelativeItem().Element(c => ComposeClient(c, r));
                        row.RelativeItem().Element(c => ComposeStay(c, r, nights));
                    });

                    col.Item().Element(c => ComposeRooms(c, r, nights));

                    col.Item().Element(c => ComposeMoney(c, r, validPayments, paid, remaining));

                    col.Item().Element(c => ComposeQrAndTerms(c, qrPng));
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, Reservation r)
    {
        container.PaddingBottom(10).BorderBottom(2).BorderColor(Blue).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(VoucherSettings.HotelName).FontSize(20).Bold().FontColor(Blue);
                col.Item().Text(VoucherSettings.Address).FontColor(Muted);
                col.Item().Text($"{VoucherSettings.Phone}  |  {VoucherSettings.Email}").FontColor(Muted);
            });

            row.ConstantItem(210).AlignRight().Column(col =>
            {
                col.Item().AlignRight().Text("BON DE RÉSERVATION").FontSize(14).Bold();
                col.Item().AlignRight().Text(r.Reference).FontSize(12).SemiBold().FontColor(Blue);
                col.Item().AlignRight().Text($"Émis le {DateTime.Now.ToString("dd/MM/yyyy", Inv)}").FontColor(Muted);
                col.Item().PaddingTop(4).AlignRight().Element(c => Badge(c, StatusText(r.Statut), StatusColor(r.Statut)));
            });
        });
    }

    private static void ComposeClient(IContainer container, Reservation r)
    {
        Box(container, "CLIENT", col =>
        {
            Field(col, "Nom", $"{r.Client?.Prenom} {r.Client?.Nom}".Trim());
            Field(col, "CIN", r.Client?.Cin);
            Field(col, "Téléphone", r.Client?.Telephone);
            Field(col, "E-mail", r.Client?.Email);
        });
    }

    private static void ComposeStay(IContainer container, Reservation r, int nights)
    {
        Box(container, "SÉJOUR", col =>
        {
            Field(col, "Arrivée", $"{r.DateArrivee.ToString("dd/MM/yyyy", Inv)} (dès {VoucherSettings.CheckIn})");
            Field(col, "Départ", $"{r.DateDepart.ToString("dd/MM/yyyy", Inv)} (avant {VoucherSettings.CheckOut})");
            Field(col, "Nuits", nights.ToString(Inv));
            Field(col, "Personnes", r.NombrePersonnes.ToString(Inv));
        });
    }

    private static void ComposeRooms(IContainer container, Reservation r, int nights)
    {
        container.Column(col =>
        {
            col.Item().PaddingBottom(4).Text("CHAMBRES RÉSERVÉES (prix de base par nuit)")
                .FontSize(9).Bold().FontColor(Muted);

            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(1.1f);
                    c.RelativeColumn(2f);
                    c.RelativeColumn(1.4f);
                    c.RelativeColumn(0.8f);
                    c.RelativeColumn(1.4f);
                });

                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Chambre");
                    h.Cell().Element(HeadCell).Text("Type");
                    h.Cell().Element(HeadCell).AlignRight().Text("Prix / nuit");
                    h.Cell().Element(HeadCell).AlignRight().Text("Nuits");
                    h.Cell().Element(HeadCell).AlignRight().Text("Total");
                });

                foreach (var line in r.Lignes)
                {
                    table.Cell().Element(BodyCell).Text(line.Chambre?.Numero ?? "-");
                    table.Cell().Element(BodyCell).Text(line.Chambre?.TypeChambre?.Nom ?? "-");
                    table.Cell().Element(BodyCell).AlignRight().Text(Money(line.PrixParNuit));
                    table.Cell().Element(BodyCell).AlignRight().Text(nights.ToString(Inv));
                    table.Cell().Element(BodyCell).AlignRight().Text(Money(line.PrixParNuit * nights));
                }
            });
        });
    }

    private static void ComposeMoney(
        IContainer container,
        Reservation r,
        List<Paiement> payments,
        decimal paid,
        decimal remaining)
    {
        var (stateText, stateColor) = remaining <= 0m && r.MontantTotal > 0m
            ? ("PAYÉ", Green)
            : paid > 0m
                ? ("PAIEMENT PARTIEL", Amber)
                : ("NON PAYÉ", Red);

        var hasDiscount = r.MontantRemise > 0m;
        var beforeDiscount = r.MontantAvantRemise > 0m ? r.MontantAvantRemise : r.MontantTotal + r.MontantRemise;

        container.Row(row =>
        {
            row.Spacing(14);

            // Payment history
            row.RelativeItem().Column(col =>
            {
                col.Item().PaddingBottom(4).Text("PAIEMENTS REÇUS").FontSize(9).Bold().FontColor(Muted);

                if (payments.Count == 0)
                {
                    col.Item().Text("Aucun paiement enregistré.").FontColor(Muted);
                    return;
                }

                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(1.6f);
                        c.RelativeColumn(1.2f);
                        c.RelativeColumn(1.3f);
                    });

                    table.Header(h =>
                    {
                        h.Cell().Element(HeadCell).Text("Date");
                        h.Cell().Element(HeadCell).Text("Mode");
                        h.Cell().Element(HeadCell).AlignRight().Text("Montant");
                    });

                    foreach (var p in payments)
                    {
                        table.Cell().Element(BodyCell).Text(p.DatePaiement.ToString("dd/MM/yyyy HH:mm", Inv));
                        table.Cell().Element(BodyCell).Text(ModeText(p.Mode));
                        table.Cell().Element(BodyCell).AlignRight().Text(Money(p.Montant));
                    }
                });
            });

            // Totals
            row.ConstantItem(230).Border(1).BorderColor(Line).Padding(10).Column(col =>
            {
                col.Spacing(4);

                if (hasDiscount)
                {
                    MoneyLine(col, "Montant avant remise", Money(beforeDiscount));
                    MoneyLine(col, DiscountLabel(r), "- " + Money(r.MontantRemise), color: Green);
                }

                MoneyLine(col, "Total", Money(r.MontantTotal), bold: true);
                MoneyLine(col, "Déjà payé", Money(paid), color: Green);
                MoneyLine(col, "Reste à payer", Money(remaining), bold: true, color: remaining > 0m ? Red : Green);

                col.Item().PaddingTop(6).AlignRight().Element(c => Badge(c, stateText, stateColor));
            });
        });
    }

    private static void ComposeQrAndTerms(IContainer container, byte[] qrPng)
    {
        container.Border(1).BorderColor(Line).Padding(10).Row(row =>
        {
            row.ConstantItem(90).Image(qrPng).FitArea();

            row.RelativeItem().PaddingLeft(12).Column(col =>
            {
                col.Spacing(3);
                col.Item().Text("Présentez ce code à la réception").Bold();
                col.Item().Text($"Arrivée à partir de {VoucherSettings.CheckIn}  -  Départ avant {VoucherSettings.CheckOut}")
                    .FontColor(Muted);
                col.Item().Text(VoucherSettings.Policy).FontColor(Muted).FontSize(9);
            });
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container.PaddingTop(6).BorderTop(1).BorderColor(Line)
            .DefaultTextStyle(t => t.FontSize(8).FontColor(Muted))
            .Row(row =>
            {
                row.RelativeItem().Text($"{VoucherSettings.HotelName}  |  {VoucherSettings.Phone}  |  {VoucherSettings.Email}");
                row.AutoItem().Text(t =>
                {
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
    }

    // =======================================================
    // SMALL BUILDING BLOCKS
    // =======================================================
    private static void Box(IContainer container, string title, Action<ColumnDescriptor> content)
    {
        container.Border(1).BorderColor(Line).Padding(10).Column(col =>
        {
            col.Spacing(3);
            col.Item().PaddingBottom(2).Text(title).FontSize(9).Bold().FontColor(Muted);
            content(col);
        });
    }

    private static void Field(ColumnDescriptor col, string label, string? value)
    {
        col.Item().Text(t =>
        {
            t.Span($"{label} : ").FontColor(Muted);
            t.Span(string.IsNullOrWhiteSpace(value) ? "-" : value).SemiBold();
        });
    }

    private static void MoneyLine(
        ColumnDescriptor col,
        string label,
        string value,
        bool bold = false,
        string? color = null)
    {
        col.Item().Row(row =>
        {
            var left = row.RelativeItem().Text(label);
            var right = row.AutoItem().Text(value);

            if (bold)
            {
                left.Bold();
                right.Bold();
            }

            if (color != null)
                right.FontColor(color);
        });
    }

    private static void Badge(IContainer container, string text, string color)
    {
        container.Background(color).PaddingHorizontal(10).PaddingVertical(3)
            .Text(text).FontSize(9).Bold().FontColor(Colors.White);
    }

    private static IContainer HeadCell(IContainer c) =>
        c.Background(Soft).Padding(6).DefaultTextStyle(t => t.FontSize(9).SemiBold().FontColor(Muted));

    private static IContainer BodyCell(IContainer c) =>
        c.BorderBottom(1).BorderColor(Line).Padding(6);

    private static string Money(decimal value) =>
        value.ToString("N2", MoneyFormat) + " MAD";

    private static string DiscountLabel(Reservation r) =>
        r.TypeRemise == DiscountKind.Percentage
            ? $"Remise ({r.ValeurRemise.ToString("0.##", MoneyFormat)} %)"
            : "Remise";

    private static string ModeText(ModePaiement mode) => mode switch
    {
        ModePaiement.Especes => "Espèces",
        ModePaiement.Carte => "Carte",
        ModePaiement.Virement => "Virement",
        _ => mode.ToString()
    };

    private static string StatusText(StatutReservation status) => status switch
    {
        StatutReservation.EnAttente => "EN ATTENTE",
        StatutReservation.Confirmee => "CONFIRMÉE",
        StatutReservation.EnCours => "EN COURS",
        StatutReservation.Terminee => "TERMINÉE",
        StatutReservation.Annulee => "ANNULÉE",
        _ => status.ToString().ToUpperInvariant()
    };

    private static string StatusColor(StatutReservation status) => status switch
    {
        StatutReservation.Confirmee or StatutReservation.EnCours => Green,
        StatutReservation.Annulee => Red,
        StatutReservation.Terminee => Muted,
        _ => Amber
    };

    private static byte[] BuildQrPng(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }

    private static string SafeFileName(string text)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(text.Select(ch => invalid.Contains(ch) ? '-' : ch).ToArray());
    }
}
