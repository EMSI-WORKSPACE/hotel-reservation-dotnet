using Hotel.Client.Infrastructure;
using Hotel.Client.Models;
using Hotel.Core.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Client.Controllers;

// Everything here needs a logged-in client. The client Id always comes from the authentication cookie:
// a reservation of another client answers 404.
[Authorize]
public class ReservationController(
    IBookingService booking,
    IVoucherService vouchers,
    ILogger<ReservationController> logger) : Controller
{
    private const int PageSize = 10;

    private int ClientId => User.GetClientId() ?? 0;

    // ===== Booking =====

    // GET /Reservation/Create?chambreId=3&arrivee=2026-12-20&depart=2026-12-22&personnes=2 : summary page
    [HttpGet]
    public async Task<IActionResult> Create([FromQuery] BookingRequest request)
    {
        var model = new BookingSummaryViewModel { Request = request };
        try
        {
            model.Quote = await booking.QuoteAsync(request.ChambreId, request.Arrivee, request.Depart,
                request.Personnes, HttpContext.RequestAborted);
        }
        catch (BookingException ex)
        {
            model.Error = ex.Message;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Quote failed");
            model.Error = "Impossible de préparer votre réservation pour le moment. Veuillez réessayer.";
        }

        return View(model);
    }

    // POST: only the room, dates and guests are taken from the form; the price is computed again on the server
    [HttpPost]
    [ActionName("Create")]
    public async Task<IActionResult> CreatePost(BookingRequest request)
    {
        try
        {
            var id = await booking.BookAsync(ClientId, request.ChambreId, request.Arrivee, request.Depart,
                request.Personnes, HttpContext.RequestAborted);
            TempData["JustBooked"] = true;
            return RedirectToAction(nameof(Confirmation), new { id });
        }
        catch (BookingException ex)
        {
            return View("Create", new BookingSummaryViewModel { Request = request, Error = ex.Message });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Booking failed");
            return View("Create", new BookingSummaryViewModel
            {
                Request = request,
                Error = "Votre réservation n'a pas pu être enregistrée. Aucun montant n'a été réservé. Veuillez réessayer."
            });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(int id)
    {
        var model = await LoadDetailsAsync(id);
        if (model is null) return NotFound();
        model.JustBooked = TempData["JustBooked"] is true;
        return View(model);
    }

    // ===== My reservations =====

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1)
    {
        try
        {
            var result = await booking.GetClientReservationsAsync(ClientId, page, PageSize, HttpContext.RequestAborted);
            return View(new MyReservationsViewModel { Result = result });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load the client's reservations");
            TempData["Error"] = "Impossible de charger vos réservations pour le moment.";
            return View(new MyReservationsViewModel());
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await LoadDetailsAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        try
        {
            await booking.CancelClientReservationAsync(ClientId, id, HttpContext.RequestAborted);
            TempData["Success"] = "Votre réservation a été annulée. Un e-mail de confirmation vous a été envoyé.";
        }
        catch (BookingException ex) when (ex.NotFound)
        {
            return NotFound();
        }
        catch (BookingException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Cancellation failed");
            TempData["Error"] = "L'annulation a échoué. Veuillez réessayer.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // ===== Voucher PDF (owner only) =====

    [HttpGet]
    public async Task<IActionResult> Voucher(int id)
    {
        var reservation = await booking.GetClientReservationAsync(ClientId, id, HttpContext.RequestAborted);
        if (reservation is null) return NotFound();

        try
        {
            var file = await vouchers.GenerateAsync(id, HttpContext.RequestAborted);
            return File(file.Content, "application/pdf", file.FileName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Voucher generation failed for {ReservationId}", id);
            TempData["Error"] = "Le voucher n'a pas pu être généré. Veuillez réessayer.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    private async Task<ReservationDetailsViewModel?> LoadDetailsAsync(int id)
    {
        var reservation = await booking.GetClientReservationAsync(ClientId, id, HttpContext.RequestAborted);
        if (reservation is null) return null;
        return new ReservationDetailsViewModel { Reservation = reservation, QrDataUri = QrImage.DataUri(reservation) };
    }
}
