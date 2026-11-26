using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Controllers;

public class TripController : Controller
{
    private readonly IRecommendationService _recommendations;
    private readonly IBudgetService _budget;
    private readonly ILogger<TripController> _logger;

    public TripController(IRecommendationService recommendations, IBudgetService budget, ILogger<TripController> logger)
    {
        _recommendations = recommendations;
        _budget = budget;
        _logger = logger;
    }

    // Step form. Optional query values pre-fill it (used by "Change preferences").
    [HttpGet]
    public async Task<IActionResult> Preferences(decimal? budget, int? days, string? startCity,
        DateTime? startDate, DateTime? endDate, int[]? interestIds)
    {
        var model = new TripPreferencesViewModel
        {
            Budget = budget.HasValue && budget > 0 ? budget : 20000m,
            Days = days is >= 1 and <= 60 ? days : 4,
            StartCity = string.IsNullOrWhiteSpace(startCity) ? "Ludhiana" : startCity,
            StartDate = startDate,
            EndDate = endDate,
            InterestIds = interestIds?.ToList() ?? new List<int>()
        };
        await FillLookupsAsync(model);
        return View(model);
    }

    // GET on purpose: results can be bookmarked and the sidebar filters re-submit the same URL.
    [HttpGet]
    public async Task<IActionResult> Recommendations([FromQuery] TripPreferencesViewModel model)
    {
        if (!Request.Query.ContainsKey("Budget"))
            return RedirectToAction(nameof(Preferences));

        if (!ModelState.IsValid)
        {
            await FillLookupsAsync(model);
            return View("Preferences", model);
        }

        try
        {
            var page = await _recommendations.GetRecommendationsAsync(model);
            return View(page);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Recommendation lookup failed (budget {Budget}, days {Days})", model.Budget, model.EffectiveDays);
            TempData["Error"] = "We couldn't load recommendations right now. Please try again.";
            return RedirectToAction(nameof(Preferences));
        }
    }

    // ---------------- Cost summary ----------------
    [HttpGet, Authorize]
    public async Task<IActionResult> Cost(int tripId, bool? includeMisc)
    {
        try
        {
            var vm = await _budget.GetSummaryAsync(tripId, UserId(), includeMisc);
            if (vm == null) return NotFound();
            return View(vm);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not build the cost summary for trip {TripId}", tripId);
            TempData["Error"] = "We couldn't load your cost summary. Please try again.";
            return RedirectToAction("Index", "Home");
        }
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> UseHotel(int tripId, int hotelId)
    {
        var result = await _budget.UseHotelAsync(tripId, hotelId, UserId());
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Cost), new { tripId });
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> UseTransport(int tripId, int transportId)
    {
        var result = await _budget.UseTransportAsync(tripId, transportId, UserId());
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Cost), new { tripId });
    }

    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private async Task FillLookupsAsync(TripPreferencesViewModel model)
    {
        model.AllInterests = await _recommendations.GetInterestsAsync();
        model.Cities = await _recommendations.GetStartCitiesAsync();
    }
}