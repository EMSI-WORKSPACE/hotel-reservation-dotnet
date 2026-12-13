using System.Diagnostics;
using Hotel.Client.Models;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Client.Controllers;

public class HomeController : Controller
{
    public IActionResult Index() => View();

    public IActionResult Privacy() => View();

    // 404 / 403 ... pages (UseStatusCodePagesWithReExecute)
    [Route("/Home/Status/{code:int}")] // any method: a failed POST is re-executed here too
    public IActionResult Status(int code)
    {
        Response.StatusCode = code;
        ViewData["Code"] = code;
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
