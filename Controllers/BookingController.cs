using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Controllers;

[Authorize]
public class BookingController : Controller
{
    private readonly IBookingService _bookings;

    public BookingController(IBookingService bookings) => _bookings = bookings;

    // Review panel + payment form
    [HttpGet]
    public async Task<IActionResult> Confirm(int tripId)
    {
        var vm = await _bookings.GetReviewAsync(tripId, UserId());
        if (vm == null) return NotFound();
        if (vm.PaidBookingId.HasValue) return RedirectToAction(nameof(Success), new { bookingId = vm.PaidBookingId });
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Pay(int tripId, [Bind(Prefix = "Payment")] PaymentFormViewModel payment)
    {
        if (!ModelState.IsValid) return await Redisplay(tripId, payment, clearSensitive: false);

        var result = await _bookings.PayAsync(tripId, payment, UserId());
        if (result.Success)
        {
            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Success), new { bookingId = result.BookingId });
        }

        ModelState.AddModelError("", result.Message);
        return await Redisplay(tripId, payment, clearSensitive: true);
    }

    [HttpGet]
    public async Task<IActionResult> Success(int bookingId)
    {
        var vm = await _bookings.GetSuccessAsync(bookingId, UserId());
        if (vm == null) return NotFound();
        if (vm.Row.PaymentStatus != PaymentStatus.Paid) return RedirectToAction(nameof(MyBookings));
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> MyBookings(string? status)
    {
        var vm = await _bookings.GetMyBookingsAsync(UserId(), status);
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int bookingId)
    {
        var result = await _bookings.CancelAsync(bookingId, UserId());
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(MyBookings));
    }

    private async Task<IActionResult> Redisplay(int tripId, PaymentFormViewModel payment, bool clearSensitive)
    {
        var vm = await _bookings.GetReviewAsync(tripId, UserId());
        if (vm == null) return NotFound();

        if (clearSensitive)
        {
            ModelState.Remove("Payment.CardNumber");
            ModelState.Remove("Payment.Cvv");
            payment.CardNumber = "";
            payment.Cvv = "";
        }
        vm.Payment = payment;
        return View("Confirm", vm);
    }

    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}