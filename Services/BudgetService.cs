using Microsoft.EntityFrameworkCore;
using STM.Data;
using STM.Helpers;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Services;

public class BudgetService : IBudgetService
{
    private sealed record Visit(int AttractionId, string Name, decimal EntryFee);

    private readonly AppDbContext _db;
    private readonly IAccountService _accounts;
    private readonly ILogger<BudgetService> _logger;

    public BudgetService(AppDbContext db, IAccountService accounts, ILogger<BudgetService> logger)
    {
        _db = db;
        _accounts = accounts;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // Summary
    // ------------------------------------------------------------------
    public async Task<CostSummaryViewModel?> GetSummaryAsync(int tripId, string identityUserId, bool? includeMisc)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return null;

        var trip = await _db.Trips
            .Include(t => t.Destination)
            .Include(t => t.Hotel)
            .Include(t => t.Transport)
            .FirstOrDefaultAsync(t => t.TripId == tripId && t.UserId == appUserId);
        if (trip == null) return null;

        var visits = (await _db.ItineraryItems.AsNoTracking()
                .Where(i => i.TripId == tripId)
                .Select(i => new { i.AttractionId, i.Attraction.Name, i.Attraction.EntryFee })
                .ToListAsync())
            .Select(i => new Visit(i.AttractionId, i.Name, i.EntryFee))
            .ToList();
        var fees = visits.Sum(v => v.EntryFee);

        var saved = await _db.Expenses.Where(e => e.TripId == tripId).ToListAsync();
        var canEdit = trip.Status == TripStatus.Planned;

        // Buffer on or off: the request wins, then what was saved last time, then on
        var misc = includeMisc ?? (saved.Count == 0 || saved.Any(e => e.Category == ExpenseCategory.Misc && e.Amount > 0m));

        CostBreakdown cost;
        if (!canEdit && saved.Count > 0)
        {
            // Booked or cancelled: show the stored numbers, never rewrite them
            decimal Get(string category) => saved.Where(e => e.Category == category).Sum(e => e.Amount);
            cost = new CostBreakdown
            {
                Hotel = Get(ExpenseCategory.Hotel),
                Transport = Get(ExpenseCategory.Transport),
                Attractions = Get(ExpenseCategory.Attractions),
                Food = Get(ExpenseCategory.Food),
                Misc = Get(ExpenseCategory.Misc),
                Budget = trip.Budget
            };
            misc = cost.Misc > 0m;
        }
        else
        {
            cost = CostCalculator.Calculate(trip.Days, trip.Hotel, trip.Transport, trip.IsRoundTrip,
                fees, trip.Destination.DailyFoodCost, trip.Budget, misc);
        }

        var vm = new CostSummaryViewModel
        {
            TripId = trip.TripId,
            DestinationId = trip.DestinationId,
            DestinationName = trip.Destination.Name,
            StartDate = trip.StartDate.Date,
            EndDate = trip.EndDate.Date,
            Days = trip.Days,
            Budget = trip.Budget,
            RoundTrip = trip.IsRoundTrip,
            Status = trip.Status,
            Hotel = trip.Hotel,
            Transport = trip.Transport,
            VisitCount = visits.Count,
            Cost = cost,
            IncludeMisc = misc,
            Lines = BuildLines(trip, cost, visits.Count, misc)
        };

        if (canEdit && cost.IsOver)
            vm.Alternatives = await BuildAlternativesAsync(trip, cost, fees, misc, visits);

        if (canEdit)
            vm.SaveFailed = !await TrySaveExpensesAsync(trip.TripId, saved, cost);

        return vm;
    }

    // ------------------------------------------------------------------
    // One-click swaps from the "Cheaper alternatives" cards
    // ------------------------------------------------------------------
    public async Task<ServiceResult> UseHotelAsync(int tripId, int hotelId, string identityUserId)
    {
        var (trip, error) = await LoadEditableTripAsync(tripId, identityUserId);
        if (trip == null) return ServiceResult.Fail(error!);

        var hotel = await _db.Hotels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.HotelId == hotelId && h.DestinationId == trip.DestinationId);
        if (hotel == null) return ServiceResult.Fail("That hotel is not available for this destination.");

        trip.HotelId = hotel.HotelId;
        return await SaveAsync($"Hotel changed to {hotel.Name}.");
    }

    public async Task<ServiceResult> UseTransportAsync(int tripId, int transportId, string identityUserId)
    {
        var (trip, error) = await LoadEditableTripAsync(tripId, identityUserId);
        if (trip == null) return ServiceResult.Fail(error!);

        var option = await _db.TransportOptions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.TransportId == transportId && t.DestinationId == trip.DestinationId);
        if (option == null) return ServiceResult.Fail("That transport option is not available for this destination.");

        trip.TransportId = option.TransportId;
        return await SaveAsync($"Transport changed to {option.Mode} ({option.Provider}).");
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private static List<CostLineViewModel> BuildLines(Trip trip, CostBreakdown c, int visitCount, bool misc)
    {
        var nights = Math.Max(trip.Days - 1, 0);
        var days = nights + 1;
        var legs = trip.IsRoundTrip ? 2 : 1;

        string hotelDetail =
            nights == 0 ? "No overnight stay on a 1-day trip"
            : trip.Hotel == null ? "No hotel selected"
            : $"{trip.Hotel.Name}: {Money.Inr(trip.Hotel.PricePerNight)} x {nights} {(nights == 1 ? "night" : "nights")}";

        string transportDetail = trip.Transport == null
            ? "No transport selected"
            : $"{trip.Transport.Mode} ({trip.Transport.Provider}): {Money.Inr(trip.Transport.Cost)} x {legs} ({(trip.IsRoundTrip ? "round trip" : "one way")})";

        return new List<CostLineViewModel>
        {
            new() { Category = ExpenseCategory.Hotel, Label = "Hotel", Icon = "bi-building", Color = "#0E7C86",
                    Amount = c.Hotel, Detail = hotelDetail },
            new() { Category = ExpenseCategory.Transport, Label = "Transport", Icon = "bi-signpost-split", Color = "#FF7A3D",
                    Amount = c.Transport, Detail = transportDetail },
            new() { Category = ExpenseCategory.Attractions, Label = "Attractions", Icon = "bi-camera", Color = "#F5A524",
                    Amount = c.Attractions,
                    Detail = visitCount == 0 ? "No visits planned yet" : $"Entry fees for {visitCount} planned {(visitCount == 1 ? "visit" : "visits")}" },
            new() { Category = ExpenseCategory.Food, Label = "Food", Icon = "bi-cup-hot", Color = "#22A06B",
                    Amount = c.Food, Detail = $"{Money.Inr(trip.Destination.DailyFoodCost)} x {days} {(days == 1 ? "day" : "days")}" },
            new() { Category = ExpenseCategory.Misc, Label = "Miscellaneous", Icon = "bi-three-dots", Color = "#6B7280",
                    Amount = c.Misc, Detail = misc ? $"10% buffer on {Money.Inr(c.Subtotal)}" : "Buffer not included" }
        };
    }

    private async Task<List<AlternativeViewModel>> BuildAlternativesAsync(
        Trip trip, CostBreakdown cost, decimal fees, bool misc, List<Visit> visits)
    {
        var days = trip.Days;
        var round = trip.IsRoundTrip;
        var food = trip.Destination.DailyFoodCost;
        var budget = trip.Budget;

        decimal NewTotal(Hotel? h, TransportOption? t, decimal f) =>
            CostCalculator.Calculate(days, h, t, round, f, food, budget, misc).Total;

        var list = new List<AlternativeViewModel>();

        // Cheaper hotels
        if (trip.Hotel != null && days > 1)
        {
            var currentPrice = trip.Hotel.PricePerNight;
            var hotels = await _db.Hotels.AsNoTracking()
                .Where(h => h.DestinationId == trip.DestinationId && h.PricePerNight < currentPrice)
                .ToListAsync();

            var picks = hotels
                .Select(h => { var nt = NewTotal(h, trip.Transport, fees); return new { Hotel = h, Saving = cost.Total - nt, Fixes = nt <= budget }; })
                .OrderByDescending(x => x.Fixes).ThenByDescending(x => x.Hotel.Rating).ThenByDescending(x => x.Saving)
                .Take(3);

            foreach (var p in picks)
                list.Add(new AlternativeViewModel
                {
                    Kind = "Hotel",
                    Id = p.Hotel.HotelId,
                    Title = p.Hotel.Name,
                    Detail = $"{p.Hotel.Stars}-star, rated {p.Hotel.Rating:0.0}, {Money.Inr(p.Hotel.PricePerNight)} per night",
                    Saving = p.Saving,
                    FixesBudget = p.Fixes
                });
        }

        // Cheaper transport on the same route
        if (trip.Transport != null)
        {
            var currentCost = trip.Transport.Cost;
            var currentId = trip.Transport.TransportId;
            var origin = trip.Transport.OriginCity;
            var options = await _db.TransportOptions.AsNoTracking()
                .Where(t => t.DestinationId == trip.DestinationId && t.OriginCity == origin
                            && t.TransportId != currentId && t.Cost < currentCost)
                .ToListAsync();

            var picks = options
                .Select(t => { var nt = NewTotal(trip.Hotel, t, fees); return new { Option = t, Saving = cost.Total - nt, Fixes = nt <= budget }; })
                .OrderByDescending(x => x.Fixes).ThenBy(x => x.Option.DurationHours).ThenByDescending(x => x.Saving)
                .Take(3);

            foreach (var p in picks)
                list.Add(new AlternativeViewModel
                {
                    Kind = "Transport",
                    Id = p.Option.TransportId,
                    Title = $"{p.Option.Mode}: {p.Option.Provider}",
                    Detail = $"{Money.Hours(p.Option.DurationHours)}, {Money.Inr(p.Option.Cost)} {(round ? "each way" : "one way")}",
                    Saving = p.Saving,
                    FixesBudget = p.Fixes
                });
        }

        // The most expensive planned visits
        foreach (var v in visits.Where(v => v.EntryFee > 0m).OrderByDescending(v => v.EntryFee).Take(3))
        {
            var nt = NewTotal(trip.Hotel, trip.Transport, fees - v.EntryFee);
            list.Add(new AlternativeViewModel
            {
                Kind = "Attraction",
                Id = v.AttractionId,
                Title = $"Skip {v.Name}",
                Detail = $"Entry fee {Money.Inr(v.EntryFee)}",
                Saving = cost.Total - nt,
                FixesBudget = nt <= budget
            });
        }

        // The buffer alone would fix it
        if (misc && cost.Misc > 0m && cost.Subtotal <= budget)
        {
            list.Add(new AlternativeViewModel
            {
                Kind = "Buffer",
                Title = "Skip the 10% buffer",
                Detail = "Your costs fit the budget without the miscellaneous buffer.",
                Saving = cost.Misc,
                FixesBudget = true
            });
        }

        return list.OrderByDescending(a => a.FixesBudget).ThenByDescending(a => a.Saving).ToList();
    }

    /// <summary>Stores one row per category. Rows are only rewritten when a number changed.</summary>
    private async Task<bool> TrySaveExpensesAsync(int tripId, List<Expense> existing, CostBreakdown c)
    {
        var wanted = new (string Category, decimal Amount)[]
        {
            (ExpenseCategory.Hotel, c.Hotel),
            (ExpenseCategory.Transport, c.Transport),
            (ExpenseCategory.Attractions, c.Attractions),
            (ExpenseCategory.Food, c.Food),
            (ExpenseCategory.Misc, c.Misc)
        };

        var unchanged = existing.Count == wanted.Length &&
                        wanted.All(w => existing.Any(e => e.Category == w.Category && e.Amount == w.Amount));
        if (unchanged) return true;

        try
        {
            _db.Expenses.RemoveRange(existing);
            foreach (var w in wanted)
                _db.Expenses.Add(new Expense { TripId = tripId, Category = w.Category, Amount = w.Amount });
            await _db.SaveChangesAsync();   // one transaction: all five rows or none
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Saving the cost estimate for trip {TripId} failed", tripId);
            return false;
        }
    }

    private async Task<(Trip? Trip, string? Error)> LoadEditableTripAsync(int tripId, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return (null, "We could not find your profile. Please log in again.");

        var trip = await _db.Trips.FirstOrDefaultAsync(t => t.TripId == tripId && t.UserId == appUserId);
        if (trip == null) return (null, "Trip not found.");
        if (trip.Status != TripStatus.Planned)
            return (null, "This trip is already booked or closed, so it can't be changed.");
        return (trip, null);
    }

    private async Task<ServiceResult> SaveAsync(string successMessage)
    {
        try
        {
            await _db.SaveChangesAsync();
            return ServiceResult.Ok(successMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Saving a trip change failed");
            return ServiceResult.Fail("We could not save your change. Please try again.");
        }
    }
}