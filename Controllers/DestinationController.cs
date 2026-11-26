using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Controllers;

public class DestinationController : Controller
{
    private readonly ITripService _trips;

    public DestinationController(ITripService trips) => _trips = trips;

    [HttpGet]
    public async Task<IActionResult> Details(int id, [FromQuery] DetailsRequest req)
    {
        req.DestinationId = id;
        var vm = await _trips.GetDetailsAsync(req, User.FindFirstValue(ClaimTypes.NameIdentifier));
        if (vm == null) return NotFound();
        return View(vm);
    }
}