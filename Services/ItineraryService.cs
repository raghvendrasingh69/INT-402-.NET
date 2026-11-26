using Microsoft.EntityFrameworkCore;
using STM.Data;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Services;

public class ItineraryService : IItineraryService
{
    // About 3 visits per day, at these start times
    private static readonly TimeSpan[] Slots =
        { TimeSpan.FromHours(9), TimeSpan.FromHours(12), TimeSpan.FromHours(15) };
    private const int MaxPerDay = 3;
    private static readonly TimeSpan LatestAutoTime = TimeSpan.FromHours(21);

    private readonly AppDbContext _db;
    private readonly IAccountService _accounts;
    private readonly ILogger<ItineraryService> _logger;

    public ItineraryService(AppDbContext db, IAccountService accounts, ILogger<ItineraryService> logger)
    {
        _db = db;
        _accounts = accounts;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // Read
    // ------------------------------------------------------------------
    public async Task<ItineraryPageViewModel?> GetAsync(int tripId, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return null;

        var trip = await _db.Trips.Include(t => t.Destination)
            .FirstOrDefaultAsync(t => t.TripId == tripId && t.UserId == appUserId);
        if (trip == null) return null;

        var items = await _db.ItineraryItems.Include(i => i.Attraction)
            .Where(i => i.TripId == tripId)
            .OrderBy(i => i.DayNumber).ThenBy(i => i.SortOrder).ThenBy(i => i.StartTime)
            .ToListAsync();

        var totalDays = trip.Days;

        // The trip was shortened after the itinerary was built: pull stray items into the last day
        var stray = items.Where(i => i.DayNumber > totalDays).ToList();
        if (stray.Count > 0)
        {
            foreach (var s in stray) s.DayNumber = totalDays;
            RenumberByTime(items.Where(i => i.DayNumber == totalDays).ToList());
            try { await _db.SaveChangesAsync(); }
            catch (Exception ex) { _logger.LogError(ex, "Could not move itinerary items into the last day of trip {TripId}", tripId); }
        }

        var days = Enumerable.Range(1, totalDays).Select(n => new ItineraryDayViewModel
        {
            DayNumber = n,
            Date = trip.StartDate.Date.AddDays(n - 1),
            Items = items.Where(i => i.DayNumber == n)
                .OrderBy(i => i.SortOrder).ThenBy(i => i.StartTime)
                .Select(i => new ItineraryItemViewModel
                {
                    ItemId = i.ItemId,
                    AttractionId = i.AttractionId,
                    Name = i.Attraction.Name,
                    Category = i.Attraction.Category,
                    Description = i.Attraction.Description,
                    EntryFee = i.Attraction.EntryFee,
                    DayNumber = i.DayNumber,
                    SortOrder = i.SortOrder,
                    StartTime = i.StartTime
                }).ToList()
        }).ToList();

        var usedIds = items.Select(i => i.AttractionId).ToList();
        var available = await _db.Attractions.AsNoTracking()
            .Where(a => a.DestinationId == trip.DestinationId && !usedIds.Contains(a.AttractionId))
            .OrderBy(a => a.Category).ThenBy(a => a.Name)
            .ToListAsync();

        return new ItineraryPageViewModel
        {
            TripId = trip.TripId,
            DestinationId = trip.DestinationId,
            DestinationName = trip.Destination.Name,
            TotalDays = totalDays,
            StartDate = trip.StartDate.Date,
            EndDate = trip.EndDate.Date,
            Budget = trip.Budget,
            RoundTrip = trip.IsRoundTrip,
            Status = trip.Status,
            Days = days,
            Available = available
        };
    }

    // ------------------------------------------------------------------
    // Generate: up to 3 attractions per day, spread evenly over the trip
    // ------------------------------------------------------------------
    public async Task<ServiceResult> GenerateAsync(int tripId, string identityUserId)
    {
        var (trip, error) = await LoadEditableTripAsync(tripId, identityUserId);
        if (trip == null) return ServiceResult.Fail(error!);

        var attractions = await _db.Attractions
            .Where(a => a.DestinationId == trip.DestinationId)
            .OrderBy(a => a.AttractionId)
            .ToListAsync();
        if (attractions.Count == 0)
            return ServiceResult.Fail("This destination has no attractions yet, so there is nothing to schedule.");

        var days = trip.Days;
        var count = Math.Min(attractions.Count, days * MaxPerDay);

        var existing = await _db.ItineraryItems.Where(i => i.TripId == tripId).ToListAsync();
        _db.ItineraryItems.RemoveRange(existing);

        var perDay = new int[days + 1];
        for (var i = 0; i < count; i++)
        {
            var day = (int)((long)i * days / count) + 1;     // spreads items evenly; never more than 3 per day
            var position = perDay[day]++;
            _db.ItineraryItems.Add(new ItineraryItem
            {
                TripId = tripId,
                AttractionId = attractions[i].AttractionId,
                DayNumber = day,
                SortOrder = position + 1,
                StartTime = Slots[Math.Min(position, Slots.Length - 1)]
            });
        }

        var left = attractions.Count - count;
        var message = $"Itinerary created: {count} {(count == 1 ? "attraction" : "attractions")} over {days} {(days == 1 ? "day" : "days")}.";
        if (left > 0) message += $" {left} more can be added with Add attraction.";
        return await SaveAsync(message);
    }

    // ------------------------------------------------------------------
    // Add
    // ------------------------------------------------------------------
    public async Task<ServiceResult> AddAsync(int tripId, int attractionId, int dayNumber, TimeSpan? startTime, string identityUserId)
    {
        var (trip, error) = await LoadEditableTripAsync(tripId, identityUserId);
        if (trip == null) return ServiceResult.Fail(error!);

        var totalDays = trip.Days;
        if (dayNumber < 1 || dayNumber > totalDays)
            return ServiceResult.Fail($"Choose a day between 1 and {totalDays}.");
        if (startTime.HasValue && CheckTime(startTime.Value) is string timeError)
            return ServiceResult.Fail(timeError);

        var attraction = await _db.Attractions.AsNoTracking()
            .FirstOrDefaultAsync(a => a.AttractionId == attractionId && a.DestinationId == trip.DestinationId);
        if (attraction == null) return ServiceResult.Fail("That attraction is not part of this destination.");

        if (await _db.ItineraryItems.AnyAsync(i => i.TripId == tripId && i.AttractionId == attractionId))
            return ServiceResult.Fail($"{attraction.Name} is already in your itinerary.");

        var dayItems = await _db.ItineraryItems
            .Where(i => i.TripId == tripId && i.DayNumber == dayNumber).ToListAsync();

        var item = new ItineraryItem
        {
            TripId = tripId,
            AttractionId = attractionId,
            DayNumber = dayNumber,
            StartTime = startTime ?? NextFreeTime(dayItems),
            SortOrder = dayItems.Count == 0 ? 1 : dayItems.Max(i => i.SortOrder) + 1
        };
        _db.ItineraryItems.Add(item);
        dayItems.Add(item);
        RenumberByTime(dayItems);

        return await SaveAsync($"{attraction.Name} added to Day {dayNumber}.");
    }

    // ------------------------------------------------------------------
    // Edit day and time
    // ------------------------------------------------------------------
    public async Task<ServiceResult> UpdateAsync(int itemId, int dayNumber, TimeSpan startTime, string identityUserId)
    {
        var (item, error) = await LoadEditableItemAsync(itemId, identityUserId);
        if (item == null) return ServiceResult.Fail(error!);

        var totalDays = item.Trip.Days;
        if (dayNumber < 1 || dayNumber > totalDays)
            return ServiceResult.Fail($"Choose a day between 1 and {totalDays}.");
        if (CheckTime(startTime) is string timeError) return ServiceResult.Fail(timeError);

        var oldDay = item.DayNumber;
        var tripItems = await _db.ItineraryItems.Where(i => i.TripId == item.TripId).ToListAsync();

        var others = tripItems.Where(i => i.DayNumber == dayNumber && i.ItemId != item.ItemId).ToList();
        item.SortOrder = (others.Count == 0 ? 0 : others.Max(i => i.SortOrder)) + 1;
        item.DayNumber = dayNumber;
        item.StartTime = startTime;
        others.Add(item);
        RenumberByTime(others);

        if (oldDay != dayNumber)
        {
            var source = tripItems.Where(i => i.DayNumber == oldDay)
                .OrderBy(i => i.SortOrder).ThenBy(i => i.StartTime).ToList();
            RenumberInOrder(source);
        }

        return await SaveAsync("Visit updated.");
    }

    // ------------------------------------------------------------------
    // Drag and drop: move to a day and position
    // ------------------------------------------------------------------
    public async Task<ServiceResult> MoveAsync(int itemId, int targetDay, int targetIndex, string identityUserId)
    {
        var (item, error) = await LoadEditableItemAsync(itemId, identityUserId);
        if (item == null) return ServiceResult.Fail(error!);

        var totalDays = item.Trip.Days;
        if (targetDay < 1 || targetDay > totalDays)
            return ServiceResult.Fail($"Choose a day between 1 and {totalDays}.");

        var tripItems = await _db.ItineraryItems.Where(i => i.TripId == item.TripId).ToListAsync();
        var oldDay = item.DayNumber;

        var source = tripItems.Where(i => i.DayNumber == oldDay && i.ItemId != item.ItemId)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.StartTime).ToList();
        var target = oldDay == targetDay
            ? source
            : tripItems.Where(i => i.DayNumber == targetDay)
                .OrderBy(i => i.SortOrder).ThenBy(i => i.StartTime).ToList();

        // The day keeps its set of times; the moved item takes the time of the slot it lands in
        var times = target.Select(i => i.StartTime).Append(item.StartTime).OrderBy(t => t).ToList();

        var index = Math.Clamp(targetIndex, 0, target.Count);
        target.Insert(index, item);
        item.DayNumber = targetDay;
        for (var n = 0; n < target.Count; n++)
        {
            target[n].SortOrder = n + 1;
            target[n].StartTime = times[n];
        }

        if (oldDay != targetDay) RenumberInOrder(source);

        return await SaveAsync("Itinerary updated.");
    }

    // ------------------------------------------------------------------
    // Delete
    // ------------------------------------------------------------------
    public async Task<ServiceResult> DeleteAsync(int itemId, string identityUserId)
    {
        var (item, error) = await LoadEditableItemAsync(itemId, identityUserId);
        if (item == null) return ServiceResult.Fail(error!);

        var name = await _db.Attractions.Where(a => a.AttractionId == item.AttractionId)
            .Select(a => a.Name).FirstOrDefaultAsync() ?? "Attraction";

        var rest = await _db.ItineraryItems
            .Where(i => i.TripId == item.TripId && i.DayNumber == item.DayNumber && i.ItemId != item.ItemId)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.StartTime).ToListAsync();

        _db.ItineraryItems.Remove(item);
        RenumberInOrder(rest);

        return await SaveAsync($"{name} removed from your itinerary.");
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private async Task<(Trip? Trip, string? Error)> LoadEditableTripAsync(int tripId, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return (null, "We could not find your profile. Please log in again.");

        var trip = await _db.Trips.FirstOrDefaultAsync(t => t.TripId == tripId && t.UserId == appUserId);
        if (trip == null) return (null, "Trip not found.");
        if (trip.Status != TripStatus.Planned)
            return (null, "This trip is already booked or closed, so its itinerary can't be changed.");
        return (trip, null);
    }

    private async Task<(ItineraryItem? Item, string? Error)> LoadEditableItemAsync(int itemId, string identityUserId)
    {
        var appUserId = await _accounts.GetAppUserIdAsync(identityUserId);
        if (appUserId == null) return (null, "We could not find your profile. Please log in again.");

        var item = await _db.ItineraryItems.Include(i => i.Trip)
            .FirstOrDefaultAsync(i => i.ItemId == itemId && i.Trip.UserId == appUserId);
        if (item == null) return (null, "Itinerary item not found.");
        if (item.Trip.Status != TripStatus.Planned)
            return (null, "This trip is already booked or closed, so its itinerary can't be changed.");
        return (item, null);
    }

    private static string? CheckTime(TimeSpan t) =>
        t < TimeSpan.Zero || t >= TimeSpan.FromHours(24) ? "Enter a start time between 00:00 and 23:59." : null;

    private static TimeSpan NextFreeTime(List<ItineraryItem> dayItems)
    {
        var used = dayItems.Select(i => i.StartTime).ToHashSet();
        foreach (var slot in Slots)
            if (!used.Contains(slot)) return slot;

        var next = dayItems.Count == 0 ? Slots[0] : dayItems.Max(i => i.StartTime) + TimeSpan.FromHours(2);
        return next > LatestAutoTime ? LatestAutoTime : next;
    }

    /// <summary>Sorts a day by start time (ties keep their old order) and renumbers SortOrder from 1.</summary>
    private static void RenumberByTime(List<ItineraryItem> dayItems)
    {
        var ordered = dayItems.OrderBy(i => i.StartTime).ThenBy(i => i.SortOrder).ToList();
        for (var n = 0; n < ordered.Count; n++) ordered[n].SortOrder = n + 1;
    }

    private static void RenumberInOrder(List<ItineraryItem> dayItems)
    {
        for (var n = 0; n < dayItems.Count; n++) dayItems[n].SortOrder = n + 1;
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
            _logger.LogError(ex, "Saving the itinerary failed");
            return ServiceResult.Fail("We could not save your changes. Please try again.");
        }
    }
}