using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Controllers;

[Authorize]
public class TransportController : Controller
{
    private readonly ITripService _trips;

    public TransportController(ITripService trips) => _trips = trips;

    [HttpPost]
    public async Task<IActionResult> Select(int id, int transportId, [FromForm] TripContext ctx, string? returnUrl)
    {
        ctx.DestinationId = id;
        var result = await _trips.SelectTransportAsync(ctx, transportId, UserId());
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return Back(id, returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int id, string? returnUrl)
    {
        var result = await _trips.ClearTransportAsync(id, UserId());
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return Back(id, returnUrl);
    }

    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private IActionResult Back(int destinationId, string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Details", "Destination", new { id = destinationId, tab = "transport" });
}