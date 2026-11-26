using Microsoft.EntityFrameworkCore;
using STM.Data;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Services;

public class TripService : ITripService
{
    private readonly AppDbContext _db;
    private readonly IAccountService _accounts;
    private readonly ILogger<TripService> _logger;

    public TripService(AppDbContext db, IAccountService accounts, ILogger<TripService> logger)
    {
        _db = db;
        _accounts = accounts;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // Details page: filters, selections and the running cost
    // ------------------------------------------------------------------
    public async Task<DestinationDetailsViewModel?> GetDetailsAsync(DetailsRequest req, string? identityUserId)
    {
        var dest = await _db.Destinations.AsNoTracking()
            .Include(x => x.Attractions)
            .Include(x => x.Hotels)
            .Include(x => x.TransportOptions)
            .Include(x => x.DestinationInterests).ThenInclude(di => di.Interest)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.DestinationId == req.DestinationId);

        if (dest == null) return null;

        // The user's draft trip for this destination (holds the saved selections)
        Trip? draft = null;
        if (!string.IsNullOrEmpty(identityUserId))
        {
            var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
            if (appUserId.HasValue)
                draft = await DraftQuery(appUserId.Value, dest.DestinationId).AsNoTracking().FirstOrDefaultAsync();
        }

        // Context: the URL wins, then the saved draft, then a default
        int days = Math.Clamp(req.Days ?? draft?.Days ?? 3, 1, 60);

        decimal? budget = null;
        if (req.Budget is > 0m) budget = req.Budget;
        else if (draft != null && draft.Budget > 0) budget = draft.Budget;

        DateTime? start = req.StartDate?.Date ?? draft?.StartDate.Date;
        if (start.HasValue && start.Value < DateTime.Today) start = null;

        bool roundTrip = req.RoundTrip ?? draft?.IsRoundTrip ?? true;

        // ---- Hotels: filter by price, rating and stars ----
        IEnumerable<Hotel> hotels = dest.Hotels;
        var totalHotels = dest.Hotels.Count;
        if (req.HotelMaxPrice is > 0m) hotels = hotels.Where(h => h.PricePerNight <= req.HotelMaxPrice!.Value);
        if (req.HotelMinRating is > 0m) hotels = hotels.Where(h => h.Rating >= req.HotelMinRating!.Value);
        if (req.HotelMinStars is > 0) hotels = hotels.Where(h => h.Stars >= req.HotelMinStars!.Value);

        var hotelList = (req.HotelSort switch
        {
            "price_desc" => hotels.OrderByDescending(h => h.PricePerNight),
            "rating" => hotels.OrderByDescending(h => h.Rating).ThenBy(h => h.PricePerNight),
            "stars" => hotels.OrderByDescending(h => h.Stars).ThenBy(h => h.PricePerNight),
            _ => hotels.OrderBy(h => h.PricePerNight)
        }).ToList();

        // ---- Transport: filter by mode, cost and duration ----
        IEnumerable<TransportOption> transports = dest.TransportOptions;
        if (!string.IsNullOrWhiteSpace(req.StartCity))
        {
            var fromCity = transports
                .Where(t => string.Equals(t.OriginCity, req.StartCity, StringComparison.OrdinalIgnoreCase)).ToList();
            if (fromCity.Count > 0) transports = fromCity;     // otherwise show every route
        }
        var totalTransports = transports.Count();

        if (!string.IsNullOrWhiteSpace(req.TransportMode)) transports = transports.Where(t => t.Mode == req.TransportMode);
        if (req.TransportMaxCost is > 0m) transports = transports.Where(t => t.Cost <= req.TransportMaxCost!.Value);
        if (req.TransportMaxHours is > 0m) transports = transports.Where(t => t.DurationHours <= req.TransportMaxHours!.Value);

        var transportList = (req.TransportSort switch
        {
            "duration" => transports.OrderBy(t => t.DurationHours).ThenBy(t => t.Cost),
            "cost_desc" => transports.OrderByDescending(t => t.Cost),
            _ => transports.OrderBy(t => t.Cost).ThenBy(t => t.DurationHours)
        }).ToList();

        // ---- Saved selections ----
        var selectedHotel = draft?.HotelId is int hid
            ? dest.Hotels.FirstOrDefault(h => h.HotelId == hid) : null;
        var selectedTransport = draft?.TransportId is int tid
            ? dest.TransportOptions.FirstOrDefault(t => t.TransportId == tid) : null;

        // ---- Running cost (same rules as the final cost summary) ----
        var nights = days - 1;
        decimal attractionFees = 0m;
        if (draft != null)
        {
            attractionFees = await _db.ItineraryItems
                .Where(i => i.TripId == draft.TripId)
                .SumAsync(i => (decimal?)i.Attraction.EntryFee) ?? 0m;
        }

        var cost = CostCalculator.Calculate(days, selectedHotel, selectedTransport, roundTrip,
        attractionFees, dest.DailyFoodCost, budget, includeMisc: false);

        var tab = req.Tab?.ToLowerInvariant();
        if (tab is not ("hotels" or "transport")) tab = "attractions";

        return new DestinationDetailsViewModel
        {
            Destination = dest,
            Attractions = dest.Attractions.OrderBy(a => a.Category).ThenBy(a => a.Name).ToList(),
            Interests = dest.DestinationInterests.Select(di => di.Interest).OrderBy(i => i.Name).ToList(),
            Hotels = hotelList,
            TotalHotels = totalHotels,
            Transports = transportList,
            TotalTransports = totalTransports,
            Filters = req,
            ActiveTab = tab,
            Days = days,
            Budget = budget,
            StartDate = start,
            StartCity = req.StartCity,
            RoundTrip = roundTrip,
            SelectedHotel = selectedHotel,
            SelectedTransport = selectedTransport,
            IsLoggedIn = !string.IsNullOrEmpty(identityUserId),
            Cost = cost
        };
    }

    // ------------------------------------------------------------------
    // Selecting and removing
    // ------------------------------------------------------------------
    public async Task<ServiceResult> SelectHotelAsync(TripContext ctx, int hotelId, string identityUserId)
    {
        var hotel = await _db.Hotels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.HotelId == hotelId && h.DestinationId == ctx.DestinationId);
        if (hotel == null) return ServiceResult.Fail("That hotel is not available for this destination.");

        var (trip, error) = await SyncDraftAsync(ctx, identityUserId);
        if (trip == null) return ServiceResult.Fail(error!);

        trip.HotelId = hotel.HotelId;
        return await SaveAsync($"Hotel selected: {hotel.Name}.");
    }

    public async Task<ServiceResult> SelectTransportAsync(TripContext ctx, int transportId, string identityUserId)
    {
        var option = await _db.TransportOptions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.TransportId == transportId && t.DestinationId == ctx.DestinationId);
        if (option == null) return ServiceResult.Fail("That transport option is not available for this destination.");

        var (trip, error) = await SyncDraftAsync(ctx, identityUserId);
        if (trip == null) return ServiceResult.Fail(error!);

        trip.TransportId = option.TransportId;
        return await SaveAsync($"Transport selected: {option.Mode} ({option.Provider}).");
    }

    public async Task<ServiceResult> ClearHotelAsync(int destinationId, string identityUserId)
    {
        var trip = await FindMyDraftAsync(destinationId, identityUserId);
        if (trip == null || trip.HotelId == null) return ServiceResult.Ok("There was no hotel to remove.");
        trip.HotelId = null;
        return await SaveAsync("Hotel removed from your trip.");
    }

    public async Task<ServiceResult> ClearTransportAsync(int destinationId, string identityUserId)
    {
        var trip = await FindMyDraftAsync(destinationId, identityUserId);
        if (trip == null || trip.TransportId == null) return ServiceResult.Ok("There was no transport to remove.");
        trip.TransportId = null;
        return await SaveAsync("Transport removed from your trip.");
    }

    public async Task<(int? TripId, string? Error)> EnsureDraftAsync(TripContext ctx, string identityUserId)
    {
        var (trip, error) = await SyncDraftAsync(ctx, identityUserId);
        if (trip == null) return (null, error);

        try
        {
            await _db.SaveChangesAsync();
            return (trip.TripId, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Creating the draft trip failed");
            return (null, "We could not start your itinerary. Please try again.");
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private IQueryable<Trip> DraftQuery(int appUserId, int destinationId) =>
    _db.Trips.Where(t => t.UserId == appUserId
                      && t.DestinationId == destinationId
                      && t.Status == TripStatus.Planned
                      && (t.Booking == null || t.Booking.PaymentStatus == PaymentStatus.Pending))
             .OrderByDescending(t => t.TripId);
    private async Task<Trip?> FindMyDraftAsync(int destinationId, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        return appUserId.HasValue ? await DraftQuery(appUserId.Value, destinationId).FirstOrDefaultAsync() : null;
    }

    /// <summary>Finds or creates the user's draft trip and copies the current context into it (not saved yet).</summary>
    private async Task<(Trip? Trip, string? Error)> SyncDraftAsync(TripContext ctx, string identityUserId)
    {
        if (ctx.Days is null or < 1 or > 60)
            return (null, "Trip length must be between 1 and 60 days.");
        if (ctx.Budget is null or <= 0m)
            return (null, "Enter your budget in the trip summary and click Update estimate first.");
        if (ctx.Budget > 100000000m)
            return (null, "Budget is too large.");

        var today = DateTime.Today;
        if (ctx.StartDate.HasValue && ctx.StartDate.Value.Date < today)
            return (null, "Start date cannot be in the past.");

        if (!await _db.Destinations.AnyAsync(d => d.DestinationId == ctx.DestinationId))
            return (null, "Destination not found.");

        await _accounts.GetProfileAsync(identityUserId);          // makes sure the Users row exists
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return (null, "We could not find your profile. Please log in again.");

        var trip = await DraftQuery(appUserId.Value, ctx.DestinationId).FirstOrDefaultAsync();

        DateTime start = ctx.StartDate?.Date
            ?? (trip != null && trip.StartDate.Date >= today ? trip.StartDate.Date : today.AddDays(7));

        if (trip == null)
        {
            trip = new Trip { UserId = appUserId.Value, DestinationId = ctx.DestinationId, Status = TripStatus.Planned };
            _db.Trips.Add(trip);
        }

        trip.StartDate = start;
        trip.EndDate = start.AddDays(ctx.Days.Value - 1);
        trip.Budget = ctx.Budget.Value;
        if (ctx.RoundTrip.HasValue) trip.IsRoundTrip = ctx.RoundTrip.Value;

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
            _logger.LogError(ex, "Saving a trip selection failed");
            return ServiceResult.Fail("We could not save your choice. Please try again.");
        }
    }
}