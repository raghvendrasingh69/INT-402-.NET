using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STM.Models;
using STM.Services;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController : Controller
{
    private readonly IAdminService _admin;

    public AdminController(IAdminService admin) => _admin = admin;

    // ---------------- Dashboard ----------------
    [HttpGet]
    public async Task<IActionResult> Index() => View(await _admin.GetDashboardAsync());

    // ---------------- Destinations ----------------
    [HttpGet]
    public async Task<IActionResult> Destinations([FromQuery] ListQuery q) =>
        View(new AdminListPage<DestinationRow>
        {
            List = await _admin.GetDestinationsAsync(q),
            Interests = await _admin.GetInterestsAsync()
        });

    [HttpPost]
    public async Task<IActionResult> SaveDestination(DestinationForm form, string? returnUrl)
    {
        if (!ModelState.IsValid) return Invalid(returnUrl, nameof(Destinations));
        return Done(await _admin.SaveDestinationAsync(form), returnUrl, nameof(Destinations));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteDestination(int id, string? returnUrl) =>
        Done(await _admin.DeleteDestinationAsync(id), returnUrl, nameof(Destinations));

    // ---------------- Hotels ----------------
    [HttpGet]
    public async Task<IActionResult> Hotels([FromQuery] ListQuery q) =>
        View(new AdminListPage<HotelRow>
        {
            List = await _admin.GetHotelsAsync(q),
            Destinations = await _admin.GetDestinationOptionsAsync()
        });

    [HttpPost]
    public async Task<IActionResult> SaveHotel(HotelForm form, string? returnUrl)
    {
        if (!ModelState.IsValid) return Invalid(returnUrl, nameof(Hotels));
        return Done(await _admin.SaveHotelAsync(form), returnUrl, nameof(Hotels));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteHotel(int id, string? returnUrl) =>
        Done(await _admin.DeleteHotelAsync(id), returnUrl, nameof(Hotels));

    // ---------------- Transport ----------------
    [HttpGet]
    public async Task<IActionResult> Transport([FromQuery] ListQuery q) =>
        View(new AdminListPage<TransportRow>
        {
            List = await _admin.GetTransportAsync(q),
            Destinations = await _admin.GetDestinationOptionsAsync()
        });

    [HttpPost]
    public async Task<IActionResult> SaveTransport(TransportForm form, string? returnUrl)
    {
        if (!ModelState.IsValid) return Invalid(returnUrl, nameof(Transport));
        return Done(await _admin.SaveTransportAsync(form), returnUrl, nameof(Transport));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteTransport(int id, string? returnUrl) =>
        Done(await _admin.DeleteTransportAsync(id), returnUrl, nameof(Transport));

    // ---------------- Attractions ----------------
    [HttpGet]
    public async Task<IActionResult> Attractions([FromQuery] ListQuery q) =>
        View(new AdminListPage<AttractionRow>
        {
            List = await _admin.GetAttractionsAsync(q),
            Destinations = await _admin.GetDestinationOptionsAsync()
        });

    [HttpPost]
    public async Task<IActionResult> SaveAttraction(AttractionForm form, string? returnUrl)
    {
        if (!ModelState.IsValid) return Invalid(returnUrl, nameof(Attractions));
        return Done(await _admin.SaveAttractionAsync(form), returnUrl, nameof(Attractions));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteAttraction(int id, string? returnUrl) =>
        Done(await _admin.DeleteAttractionAsync(id), returnUrl, nameof(Attractions));

    // ---------------- Users and bookings ----------------
    [HttpGet]
    public async Task<IActionResult> Users([FromQuery] ListQuery q) =>
        View(new AdminListPage<UserRow> { List = await _admin.GetUsersAsync(q) });

    [HttpGet]
    public async Task<IActionResult> Bookings([FromQuery] ListQuery q) =>
        View(new AdminListPage<AdminBookingRow> { List = await _admin.GetBookingsAsync(q) });

    [HttpPost]
    public async Task<IActionResult> CancelBooking(int id, string? returnUrl) =>
        Done(await _admin.CancelBookingAsync(id), returnUrl, nameof(Bookings));

    // ---------------- Helpers ----------------
    private IActionResult Done(ServiceResult result, string? returnUrl, string fallbackAction)
    {
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return Back(returnUrl, fallbackAction);
    }

    private IActionResult Invalid(string? returnUrl, string fallbackAction)
    {
        var messages = ModelState.Values.SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().Take(3);
        TempData["Error"] = "Nothing was saved. " + string.Join(" ", messages);
        return Back(returnUrl, fallbackAction);
    }

    private IActionResult Back(string? returnUrl, string fallbackAction) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(fallbackAction);
}