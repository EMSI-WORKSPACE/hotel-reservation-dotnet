using Hotel.Client.Models;
using Hotel.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Client.Controllers;

public class RoomsController(IBookingService booking, ILogger<RoomsController> logger) : Controller
{
    private const int PageSize = 9;

    // GET /Rooms?arrivee=2026-12-20&depart=2026-12-22&personnes=2&typeId=&prixMax=&capaciteMin=&tri=price&page=1
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] RoomSearchForm form)
    {
        var model = new RoomsPageViewModel { Form = form };
        try
        {
            model.Types = await booking.GetRoomTypesAsync(HttpContext.RequestAborted);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load room types");
            model.Error = "Le service est momentanément indisponible. Veuillez réessayer plus tard.";
            return View(model);
        }

        // No dates yet: show the form only (with today / tomorrow suggested)
        if (form.Arrivee is null && form.Depart is null)
        {
            form.Arrivee = DateTime.Today;
            form.Depart = DateTime.Today.AddDays(1);
            return View(model);
        }

        if (form.Arrivee is null || form.Depart is null)
        {
            model.Error = "Choisissez une date d'arrivée et une date de départ.";
            return View(model);
        }

        try
        {
            model.Result = await booking.SearchAvailableAsync(new RoomSearch
            {
                Arrival = form.Arrivee.Value,
                Departure = form.Depart.Value,
                Guests = form.Personnes,
                TypeId = form.TypeId,
                MaxPricePerNight = form.PrixMax,
                MinCapacity = form.CapaciteMin,
                Sort = form.Tri,
                Page = form.Page,
                PageSize = PageSize
            }, HttpContext.RequestAborted);
            form.Page = model.Result.Page;
        }
        catch (BookingException ex)
        {
            model.Error = ex.Message;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Room search failed");
            model.Error = "La recherche a échoué. Veuillez réessayer.";
        }

        return View(model);
    }

    // GET /Rooms/Type/5?arrivee=...&depart=...&personnes=2
    [HttpGet]
    public async Task<IActionResult> Type(int id, DateTime? arrivee, DateTime? depart, int personnes = 1)
    {
        var type = await booking.GetRoomTypeAsync(id, arrivee, depart, HttpContext.RequestAborted);
        if (type is null) return NotFound();

        return View(new RoomTypePageViewModel
        {
            Type = type,
            Arrivee = arrivee,
            Depart = depart,
            Personnes = Math.Max(1, personnes)
        });
    }
}
