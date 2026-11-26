using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STM.Services;
using STM.Services.Interfaces;
using STM.ViewModels;
using System.Security.Claims;

namespace STM.Controllers;

[Authorize]
public class ItineraryController : Controller
{
    private readonly IItineraryService _itinerary;
    private readonly ITripService _trips;

    public ItineraryController(IItineraryService itinerary, ITripService trips)
    {
        _itinerary = itinerary;
        _trips = trips;
    }

    // "Build my itinerary" on the destination page: saves the draft trip, then opens it
    [HttpPost]
    public async Task<IActionResult> Start(int id, [FromForm] TripContext ctx, string? returnUrl)
    {
        ctx.DestinationId = id;
        var (tripId, error) = await _trips.EnsureDraftAsync(ctx, UserId());
        if (tripId == null)
        {
            TempData["Error"] = error;
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction("Details", "Destination", new { id });
        }
        return RedirectToAction(nameof(Index), new { tripId });
    }

    [HttpGet]
    public async Task<IActionResult> Index(int tripId)
    {
        var vm = await _itinerary.GetAsync(tripId, UserId());
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Generate(int tripId)
    {
        var result = await _itinerary.GenerateAsync(tripId, UserId());
        return Finish(result, tripId);
    }

    [HttpPost]
    public async Task<IActionResult> Add(int tripId, int attractionId, int dayNumber, TimeSpan? startTime)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please enter a valid time, or leave it empty for an automatic time.";
            return RedirectToAction(nameof(Index), new { tripId });
        }
        var result = await _itinerary.AddAsync(tripId, attractionId, dayNumber, startTime, UserId());
        return Finish(result, tripId);
    }

    [HttpPost]
    public async Task<IActionResult> Update(int itemId, int tripId, int dayNumber, TimeSpan startTime)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please enter a valid start time.";
            return RedirectToAction(nameof(Index), new { tripId });
        }
        var result = await _itinerary.UpdateAsync(itemId, dayNumber, startTime, UserId());
        return Finish(result, tripId);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int itemId, int tripId)
    {
        var result = await _itinerary.DeleteAsync(itemId, UserId());
        return Finish(result, tripId);
    }

    // Called by drag and drop (fetch). Returns JSON and the page reloads on success.
    [HttpPost]
    public async Task<IActionResult> Move(int itemId, int targetDay, int targetIndex)
    {
        var result = await _itinerary.MoveAsync(itemId, targetDay, targetIndex, UserId());
        if (result.Success) TempData["Success"] = result.Message;
        var body = new { success = result.Success, message = result.Message };
        return result.Success ? Ok(body) : BadRequest(body);
    }

    private IActionResult Finish(ServiceResult result, int tripId)
    {
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index), new { tripId });
    }

    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}