using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Controllers;

public class HomeController : Controller
{
    private readonly IRecommendationService _recommendations;
    private readonly ILogger<HomeController> _logger;

    public HomeController(IRecommendationService recommendations, ILogger<HomeController> logger)
    {
        _recommendations = recommendations;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var vm = new HomeViewModel();
        try
        {
            vm.Interests = await _recommendations.GetInterestsAsync();
            vm.Cities = await _recommendations.GetStartCitiesAsync();
            vm.Popular = await _recommendations.GetPopularAsync(4);   // four tiles in one row
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not load data for the home page");   // the page still renders
        }
        return View(vm);
    }

    public IActionResult Privacy() => View();

    // Unhandled exceptions land here. The exception itself is already logged by the framework.
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]     // a failed POST is re-run against this action
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    // 404, 403, 400 and so on. Named HttpStatus so it does not hide ControllerBase.StatusCode.
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [ActionName("StatusCode")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult HttpStatus(int code)
    {
        var original = HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath;
        if (code >= 400) _logger.LogInformation("HTTP {Code} for {Path}", code, original ?? "(direct request)");

        var vm = code switch
        {
            404 => new StatusPageViewModel
            {
                Code = 404,
                Icon = "bi-compass",
                Title = "Page not found",
                Message = "We couldn't find the page you were looking for. The link may be wrong, or the page may have moved."
            },
            403 => new StatusPageViewModel
            {
                Code = 403,
                Icon = "bi-shield-lock",
                Title = "Access denied",
                Message = "You don't have permission to open this page."
            },
            401 => new StatusPageViewModel
            {
                Code = 401,
                Icon = "bi-person-lock",
                Title = "Please log in",
                Message = "You need to log in to see this page."
            },
            400 => new StatusPageViewModel
            {
                Code = 400,
                Icon = "bi-exclamation-circle",
                Title = "That request didn't look right",
                Message = "Something was missing or invalid. Please go back and try again."
            },
            >= 500 => new StatusPageViewModel
            {
                Code = code,
                Icon = "bi-tools",
                Title = "Something went wrong on our side",
                Message = "Please try again in a moment."
            },
            _ => new StatusPageViewModel
            {
                Code = code,
                Icon = "bi-info-circle",
                Title = "Something unexpected happened",
                Message = "Please go back and try again."
            }
        };
        return View("StatusCode", vm);
    }

    // Development only: throws on purpose so you can see the friendly error page and the log entry.
    [HttpGet]
    public IActionResult Crash([FromServices] IWebHostEnvironment env)
    {
        if (!env.IsDevelopment()) return NotFound();
        throw new InvalidOperationException("Test crash (Phase 9 error page check).");
    }
}