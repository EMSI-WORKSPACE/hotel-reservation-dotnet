using System.Diagnostics;
using Hotel.Client.Models;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Client.Controllers;

public class HomeController : Controller
{
    public IActionResult Index(string? tab = "chambres")

    {
        ViewData["ActiveTab"] = string.IsNullOrWhiteSpace(tab) ? "chambres" : tab.ToLowerInvariant();
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}