using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using STM.Data;
using STM.Helpers;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Services;

public class BookingService : IBookingService
{
    private const string DeclineCard = "4000000000000002";

    private readonly AppDbContext _db;
    private readonly IAccountService _accounts;
    private readonly IBudgetService _budget;
    private readonly IItineraryService _itinerary;
    private readonly ILogger<BookingService> _logger;

    public BookingService(AppDbContext db, IAccountService accounts, IBudgetService budget,
        IItineraryService itinerary, ILogger<BookingService> logger)
    {
        _db = db;
        _accounts = accounts;
        _budget = budget;
        _itinerary = itinerary;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // Review panel
    // ------------------------------------------------------------------
    public async Task<BookingReviewViewModel?> GetReviewAsync(int tripId, string identityUserId)
    {
        var summary = await _budget.GetSummaryAsync(tripId, identityUserId, null);   // also null for someone else's trip
        if (summary == null) return null;

        var itinerary = await _itinerary.GetAsync(tripId, identityUserId);
        var booking = await _db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.TripId == tripId);

        return new BookingReviewViewModel
        {
            Summary = summary,
            Days = itinerary?.Days.Where(d => d.Items.Any()).ToList() ?? new List<ItineraryDayViewModel>(),
            PendingBookingId = booking != null && booking.PaymentStatus == PaymentStatus.Pending ? booking.BookingId : null,
            PaidBookingId = booking != null && booking.PaymentStatus == PaymentStatus.Paid ? booking.BookingId : null,
            NeedsHotel = summary.Nights > 0 && summary.Hotel == null,
            NeedsTransport = summary.Transport == null,
            StartDatePassed = summary.StartDate.Date < DateTime.Today
        };
    }

    // ------------------------------------------------------------------
    // Confirm and pay: Pending booking -> simulated payment -> Paid + Trip Booked
    // ------------------------------------------------------------------
    public async Task<PaymentResult> PayAsync(int tripId, PaymentFormViewModel payment, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return Fail("We could not find your profile. Please log in again.");

        var trip = await _db.Trips
            .Include(t => t.Booking)
            .FirstOrDefaultAsync(t => t.TripId == tripId && t.UserId == appUserId);
        if (trip == null) return Fail("Trip not found.");

        // Double click or refresh after paying: just show the confirmation again
        if (trip.Booking != null && trip.Booking.PaymentStatus == PaymentStatus.Paid)
            return new PaymentResult(true, "This trip is already booked.", trip.Booking.BookingId);

        if (trip.Status != TripStatus.Planned)
            return Fail("This trip is already booked or closed.");

        var problem = FindProblem(trip);
        if (problem != null) return Fail(problem);

        // Price: this also stores the latest estimate in Expenses
        var summary = await _budget.GetSummaryAsync(tripId, identityUserId, null);
        if (summary == null) return Fail("Trip not found.");
        var total = summary.Cost.Total;

        // ---- Step 1: Booking (Pending) ----
        var booking = trip.Booking;
        try
        {
            if (booking == null)
            {
                booking = new Booking
                {
                    TripId = tripId,
                    TotalAmount = total,
                    PaymentStatus = PaymentStatus.Pending,
                    BookingDate = DateTime.UtcNow
                };
                _db.Bookings.Add(booking);
            }
            else
            {
                booking.TotalAmount = total;          // the price may have changed since the last attempt
                booking.BookingDate = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Another request created the booking at the same moment (one booking per trip)
            _logger.LogWarning(ex, "Booking insert collided for trip {TripId}", tripId);
            _db.ChangeTracker.Clear();
            var existing = await _db.Bookings.FirstOrDefaultAsync(b => b.TripId == tripId);
            if (existing == null) return Fail("We could not start your booking. Please try again.");
            if (existing.PaymentStatus == PaymentStatus.Paid)
                return new PaymentResult(true, "This trip is already booked.", existing.BookingId);
            return Fail("Your booking is being processed. Please wait a moment and try again.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Creating the pending booking for trip {TripId} failed", tripId);
            return Fail("We could not start your booking. Please try again.");
        }

        // ---- Step 2: simulated payment (card data is never stored or logged) ----
        var digits = new string((payment.CardNumber ?? "").Where(char.IsDigit).ToArray());
        if (digits == DeclineCard)
        {
            _logger.LogWarning("Payment declined for booking {BookingId} (trip {TripId}, amount {Amount})",
                booking.BookingId, tripId, total);
            return new PaymentResult(false, "Your card was declined. Please try a different card.", booking.BookingId);
        }

        // ---- Step 3: Paid + Trip Booked, saved together ----
        try
        {
            booking.PaymentStatus = PaymentStatus.Paid;
            booking.PaymentReference = "PAY-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            booking.BookingDate = DateTime.UtcNow;
            trip.Status = TripStatus.Booked;
            await _db.SaveChangesAsync();      // one SaveChanges is one transaction: both rows change or neither

            _logger.LogInformation("Booking {BookingId} paid for trip {TripId}", booking.BookingId, tripId);
            return new PaymentResult(true, "Payment received. Your trip is booked!", booking.BookingId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Confirming booking {BookingId} for trip {TripId} failed after payment", booking.BookingId, tripId);
            return new PaymentResult(false,
                "We could not confirm your booking. Nothing was changed, so please try again.", booking.BookingId);
        }
    }

    // ------------------------------------------------------------------
    // Success page and My Bookings (both read vw_UserBookings)
    // ------------------------------------------------------------------
    public async Task<BookingSuccessViewModel?> GetSuccessAsync(int bookingId, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return null;

        var row = await _db.UserBookings.AsNoTracking()
            .FirstOrDefaultAsync(b => b.BookingId == bookingId && b.UserId == appUserId);
        if (row == null) return null;

        var visits = await _db.ItineraryItems.CountAsync(i => i.TripId == row.TripId);
        return new BookingSuccessViewModel { Row = row, Visits = visits };
    }

    public async Task<MyBookingsViewModel> GetMyBookingsAsync(string identityUserId, string? status)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        var rows = appUserId == null
            ? new List<UserBookingRow>()
            : await _db.UserBookings.AsNoTracking()
                .Where(b => b.UserId == appUserId)
                .OrderByDescending(b => b.BookingDate)
                .ToListAsync();

        bool IsCancelled(UserBookingRow b) => b.PaymentStatus is PaymentStatus.Refunded or PaymentStatus.Cancelled;

        var f = (status ?? "").ToLowerInvariant();
        var filter = f is "paid" or "pending" or "cancelled" ? f : "all";

        IEnumerable<UserBookingRow> shown = filter switch
        {
            "paid" => rows.Where(b => b.PaymentStatus == PaymentStatus.Paid),
            "pending" => rows.Where(b => b.PaymentStatus == PaymentStatus.Pending),
            "cancelled" => rows.Where(IsCancelled),
            _ => rows
        };

        return new MyBookingsViewModel
        {
            Bookings = shown.ToList(),
            Filter = filter,
            CountAll = rows.Count,
            CountPaid = rows.Count(b => b.PaymentStatus == PaymentStatus.Paid),
            CountPending = rows.Count(b => b.PaymentStatus == PaymentStatus.Pending),
            CountCancelled = rows.Count(IsCancelled)
        };
    }

    // ------------------------------------------------------------------
    // Cancel: dbo.sp_CancelBooking does the work in one transaction
    // ------------------------------------------------------------------
    public async Task<ServiceResult> CancelAsync(int bookingId, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return ServiceResult.Fail("We could not find your profile. Please log in again.");

        var row = await _db.UserBookings.AsNoTracking()
            .FirstOrDefaultAsync(b => b.BookingId == bookingId && b.UserId == appUserId);
        if (row == null) return ServiceResult.Fail("Booking not found.");

        if (row.PaymentStatus is not (PaymentStatus.Paid or PaymentStatus.Pending))
            return ServiceResult.Fail("This booking has already been cancelled.");
        if (row.PaymentStatus == PaymentStatus.Paid && row.StartDate.Date < DateTime.Today)
            return ServiceResult.Fail("This trip has already started, so it can't be cancelled online.");

        var wasPaid = row.PaymentStatus == PaymentStatus.Paid;
        var uid = appUserId.Value;

        try
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC dbo.sp_CancelBooking @BookingId = {bookingId}, @UserId = {uid}");
        }
        catch (SqlException ex) when (ex.Number is 50010 or 50011)
        {
            _logger.LogWarning(ex, "Cancel rejected for booking {BookingId}", bookingId);
            return ServiceResult.Fail(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cancelling booking {BookingId} failed", bookingId);
            return ServiceResult.Fail("We could not cancel this booking. Please try again.");
        }

        return ServiceResult.Ok(wasPaid
            ? $"Booking {row.Reference} cancelled. {Money.Inr(row.TotalAmount)} will be refunded."
            : $"Booking {row.Reference} cancelled.");
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private static string? FindProblem(Trip trip)
    {
        if (trip.StartDate.Date < DateTime.Today)
            return "The trip start date has passed. Choose new dates on the destination page.";
        if (trip.Nights > 0 && trip.HotelId == null)
            return "Choose a hotel before booking.";
        if (trip.TransportId == null)
            return "Choose a transport option before booking.";
        return null;
    }

    private static PaymentResult Fail(string message) => new(false, message, null);
}