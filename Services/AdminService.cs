using System.Linq.Expressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using STM.Data;
using STM.Helpers;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Services;

public class AdminService : IAdminService
{
    private const int PageSize = 10;

    private readonly AppDbContext _db;
    private readonly ILogger<AdminService> _logger;

    public AdminService(AppDbContext db, ILogger<AdminService> logger)
    {
        _db = db;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // Shared helpers
    // ------------------------------------------------------------------
    private static IOrderedQueryable<T> Order<T, K>(IQueryable<T> q, Expression<Func<T, K>> key, bool desc) =>
        desc ? q.OrderByDescending(key) : q.OrderBy(key);

    private static async Task<PagedList<T>> PageAsync<T>(IQueryable<T> q, ListQuery query)
    {
        var total = await q.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        query.Page = Math.Clamp(query.Page, 1, pages);
        var items = await q.Skip((query.Page - 1) * PageSize).Take(PageSize).ToListAsync();
        return new PagedList<T> { Items = items, Query = query, Total = total, PageSize = PageSize };
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task<ServiceResult> SaveAsync(string message)
    {
        try
        {
            await _db.SaveChangesAsync();
            return ServiceResult.Ok(message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Admin save failed");
            return ServiceResult.Fail("We could not save that change. Please try again.");
        }
    }

    public Task<List<SelectOption>> GetDestinationOptionsAsync() =>
        _db.Destinations.AsNoTracking().OrderBy(d => d.Name)
            .Select(d => new SelectOption { Id = d.DestinationId, Name = d.Name }).ToListAsync();

    public Task<List<Interest>> GetInterestsAsync() =>
        _db.Interests.AsNoTracking().OrderBy(i => i.InterestId).ToListAsync();

    // ------------------------------------------------------------------
    // Dashboard
    // ------------------------------------------------------------------
    public async Task<DashboardViewModel> GetDashboardAsync()
    {
        var vm = new DashboardViewModel
        {
            TotalBookings = await _db.Bookings.CountAsync(),
            PaidBookings = await _db.Bookings.CountAsync(b => b.PaymentStatus == PaymentStatus.Paid),
            PendingBookings = await _db.Bookings.CountAsync(b => b.PaymentStatus == PaymentStatus.Pending),
            CancelledBookings = await _db.Bookings.CountAsync(b =>
                b.PaymentStatus == PaymentStatus.Refunded || b.PaymentStatus == PaymentStatus.Cancelled),
            Revenue = await _db.Bookings.Where(b => b.PaymentStatus == PaymentStatus.Paid)
                          .SumAsync(b => (decimal?)b.TotalAmount) ?? 0m,
            Users = await _db.AppUsers.CountAsync(),
            Destinations = await _db.Destinations.CountAsync()
        };

        vm.Top = await _db.Bookings.AsNoTracking()
            .Where(b => b.PaymentStatus == PaymentStatus.Paid)
            .GroupBy(b => b.Trip.Destination.Name)
            .Select(g => new TopDestinationRow { Name = g.Key, Bookings = g.Count(), Revenue = g.Sum(b => b.TotalAmount) })
            .OrderByDescending(r => r.Bookings).ThenByDescending(r => r.Revenue)
            .Take(5).ToListAsync();

        vm.Recent = await ToBookingRows(_db.Bookings.AsNoTracking())
            .OrderByDescending(r => r.BookingDate).Take(6).ToListAsync();

        return vm;
    }

    // ------------------------------------------------------------------
    // Destinations
    // ------------------------------------------------------------------
    public async Task<PagedList<DestinationRow>> GetDestinationsAsync(ListQuery query)
    {
        IQueryable<Destination> q = _db.Destinations.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(d => d.Name.Contains(s) || (d.State != null && d.State.Contains(s)));
        }

        var desc = query.Desc;
        q = query.Sort switch
        {
            "state" => Order(q, d => d.State, desc),
            "cost" => Order(q, d => d.AvgDailyCost, desc),
            "food" => Order(q, d => d.DailyFoodCost, desc),
            "season" => Order(q, d => d.BestSeason, desc),
            _ => Order(q, d => d.Name, desc)
        };

        var rows = q.Select(d => new DestinationRow
        {
            Id = d.DestinationId,
            Name = d.Name,
            State = d.State,
            Description = d.Description,
            ImageUrl = d.ImageUrl,
            AvgDailyCost = d.AvgDailyCost,
            DailyFoodCost = d.DailyFoodCost,
            BestSeason = d.BestSeason,
            InterestIds = d.DestinationInterests.Select(di => di.InterestId).ToList(),
            HotelCount = d.Hotels.Count(),
            TransportCount = d.TransportOptions.Count(),
            AttractionCount = d.Attractions.Count(),
            TripCount = _db.Trips.Count(t => t.DestinationId == d.DestinationId)
        });
        return await PageAsync(rows, query);
    }

    public async Task<ServiceResult> SaveDestinationAsync(DestinationForm f)
    {
        var name = f.Name.Trim();
        if (await _db.Destinations.AnyAsync(d => d.Name == name && d.DestinationId != f.Id))
            return ServiceResult.Fail($"A destination named {name} already exists.");

        Destination d;
        if (f.Id == 0)
        {
            d = new Destination();
            _db.Destinations.Add(d);
        }
        else
        {
            var existing = await _db.Destinations.Include(x => x.DestinationInterests)
                .FirstOrDefaultAsync(x => x.DestinationId == f.Id);
            if (existing == null) return ServiceResult.Fail("Destination not found.");
            d = existing;
        }

        d.Name = name;
        d.State = Clean(f.State);
        d.Description = Clean(f.Description);
        d.ImageUrl = Clean(f.ImageUrl);
        d.AvgDailyCost = f.AvgDailyCost;
        d.DailyFoodCost = f.DailyFoodCost;
        d.BestSeason = Clean(f.BestSeason);

        // Interests: keep the valid ones, drop the rest
        var wanted = f.InterestIds.Distinct().ToList();
        var valid = await _db.Interests.Where(i => wanted.Contains(i.InterestId)).Select(i => i.InterestId).ToListAsync();
        _db.DestinationInterests.RemoveRange(d.DestinationInterests.Where(x => !valid.Contains(x.InterestId)).ToList());
        foreach (var id in valid.Where(id => d.DestinationInterests.All(x => x.InterestId != id)))
            d.DestinationInterests.Add(new DestinationInterest { InterestId = id });

        return await SaveAsync(f.Id == 0 ? $"{name} added." : $"{name} updated.");
    }

    public async Task<ServiceResult> DeleteDestinationAsync(int id)
    {
        var d = await _db.Destinations.AsNoTracking().FirstOrDefaultAsync(x => x.DestinationId == id);
        if (d == null) return ServiceResult.Fail("Destination not found.");

        var trips = await _db.Trips.CountAsync(t => t.DestinationId == id);
        if (trips > 0)
            return ServiceResult.Fail($"{d.Name} has {trips} {(trips == 1 ? "trip" : "trips")} planned or booked, so it can't be deleted.");

        try
        {
            await using var tx = await _db.Database.BeginTransactionAsync();
            await _db.Attractions.Where(a => a.DestinationId == id).ExecuteDeleteAsync();
            await _db.Hotels.Where(h => h.DestinationId == id).ExecuteDeleteAsync();
            await _db.TransportOptions.Where(t => t.DestinationId == id).ExecuteDeleteAsync();
            await _db.DestinationInterests.Where(di => di.DestinationId == id).ExecuteDeleteAsync();
            await _db.Destinations.Where(x => x.DestinationId == id).ExecuteDeleteAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok($"{d.Name} and its hotels, transport and attractions were deleted.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Deleting destination {Id} failed", id);
            return ServiceResult.Fail("We could not delete that destination. Please try again.");
        }
    }

    // ------------------------------------------------------------------
    // Hotels
    // ------------------------------------------------------------------
    public async Task<PagedList<HotelRow>> GetHotelsAsync(ListQuery query)
    {
        IQueryable<Hotel> q = _db.Hotels.AsNoTracking();
        if (query.DestinationId.HasValue) q = q.Where(h => h.DestinationId == query.DestinationId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(h => h.Name.Contains(s) || h.Destination.Name.Contains(s) || (h.Category != null && h.Category.Contains(s)));
        }

        var desc = query.Desc;
        q = query.Sort switch
        {
            "name" => Order(q, h => h.Name, desc),
            "stars" => Order(q, h => h.Stars, desc),
            "rating" => Order(q, h => h.Rating, desc),
            "price" => Order(q, h => h.PricePerNight, desc),
            "category" => Order(q, h => h.Category, desc),
            _ => Order(q, h => h.Destination.Name, desc)
        };

        var rows = q.Select(h => new HotelRow
        {
            Id = h.HotelId,
            DestinationId = h.DestinationId,
            DestinationName = h.Destination.Name,
            Name = h.Name,
            Stars = h.Stars,
            Rating = h.Rating,
            PricePerNight = h.PricePerNight,
            Category = h.Category,
            ImageUrl = h.ImageUrl,
            TripCount = _db.Trips.Count(t => t.HotelId == h.HotelId)
        });
        return await PageAsync(rows, query);
    }

    public async Task<ServiceResult> SaveHotelAsync(HotelForm f)
    {
        if (!await _db.Destinations.AnyAsync(d => d.DestinationId == f.DestinationId))
            return ServiceResult.Fail("Choose a valid destination.");

        var name = f.Name.Trim();
        if (await _db.Hotels.AnyAsync(h => h.DestinationId == f.DestinationId && h.Name == name && h.HotelId != f.Id))
            return ServiceResult.Fail("This destination already has a hotel with that name.");

        Hotel h;
        if (f.Id == 0)
        {
            h = new Hotel();
            _db.Hotels.Add(h);
        }
        else
        {
            var existing = await _db.Hotels.FirstOrDefaultAsync(x => x.HotelId == f.Id);
            if (existing == null) return ServiceResult.Fail("Hotel not found.");
            if (existing.DestinationId != f.DestinationId && await _db.Trips.AnyAsync(t => t.HotelId == f.Id))
                return ServiceResult.Fail("This hotel is used by existing trips, so it can't be moved to another destination.");
            h = existing;
        }

        h.DestinationId = f.DestinationId;
        h.Name = name;
        h.Stars = (byte)f.Stars;
        h.Rating = f.Rating;
        h.PricePerNight = f.PricePerNight;
        h.Category = Clean(f.Category);
        h.ImageUrl = Clean(f.ImageUrl);

        return await SaveAsync(f.Id == 0 ? $"{name} added." : $"{name} updated.");
    }

    public async Task<ServiceResult> DeleteHotelAsync(int id)
    {
        var h = await _db.Hotels.AsNoTracking().FirstOrDefaultAsync(x => x.HotelId == id);
        if (h == null) return ServiceResult.Fail("Hotel not found.");

        var trips = await _db.Trips.CountAsync(t => t.HotelId == id);
        if (trips > 0)
            return ServiceResult.Fail($"{h.Name} is used by {trips} {(trips == 1 ? "trip" : "trips")}, so it can't be deleted.");

        try
        {
            await _db.Hotels.Where(x => x.HotelId == id).ExecuteDeleteAsync();
            return ServiceResult.Ok($"{h.Name} deleted.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Deleting hotel {Id} failed", id);
            return ServiceResult.Fail("We could not delete that hotel. Please try again.");
        }
    }

    // ------------------------------------------------------------------
    // Transport
    // ------------------------------------------------------------------
    public async Task<PagedList<TransportRow>> GetTransportAsync(ListQuery query)
    {
        IQueryable<TransportOption> q = _db.TransportOptions.AsNoTracking();
        if (query.DestinationId.HasValue) q = q.Where(t => t.DestinationId == query.DestinationId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(t => t.Destination.Name.Contains(s) || t.OriginCity.Contains(s) || t.Mode.Contains(s)
                             || (t.Provider != null && t.Provider.Contains(s)));
        }

        var desc = query.Desc;
        q = query.Sort switch
        {
            "origin" => Order(q, t => t.OriginCity, desc),
            "mode" => Order(q, t => t.Mode, desc),
            "provider" => Order(q, t => t.Provider, desc),
            "cost" => Order(q, t => t.Cost, desc),
            "duration" => Order(q, t => t.DurationHours, desc),
            _ => Order(q, t => t.Destination.Name, desc)
        };

        var rows = q.Select(t => new TransportRow
        {
            Id = t.TransportId,
            DestinationId = t.DestinationId,
            DestinationName = t.Destination.Name,
            OriginCity = t.OriginCity,
            Mode = t.Mode,
            Provider = t.Provider,
            Cost = t.Cost,
            DurationHours = t.DurationHours,
            TripCount = _db.Trips.Count(x => x.TransportId == t.TransportId)
        });
        return await PageAsync(rows, query);
    }

    public async Task<ServiceResult> SaveTransportAsync(TransportForm f)
    {
        if (!await _db.Destinations.AnyAsync(d => d.DestinationId == f.DestinationId))
            return ServiceResult.Fail("Choose a valid destination.");
        if (!TransportMode.All.Contains(f.Mode))
            return ServiceResult.Fail("Mode must be Flight, Train, Bus or Car.");

        TransportOption t;
        if (f.Id == 0)
        {
            t = new TransportOption();
            _db.TransportOptions.Add(t);
        }
        else
        {
            var existing = await _db.TransportOptions.FirstOrDefaultAsync(x => x.TransportId == f.Id);
            if (existing == null) return ServiceResult.Fail("Transport option not found.");
            if (existing.DestinationId != f.DestinationId && await _db.Trips.AnyAsync(x => x.TransportId == f.Id))
                return ServiceResult.Fail("This option is used by existing trips, so it can't be moved to another destination.");
            t = existing;
        }

        t.DestinationId = f.DestinationId;
        t.OriginCity = f.OriginCity.Trim();
        t.Mode = f.Mode;
        t.Provider = Clean(f.Provider);
        t.Cost = f.Cost;
        t.DurationHours = f.DurationHours;

        return await SaveAsync(f.Id == 0 ? "Transport option added." : "Transport option updated.");
    }

    public async Task<ServiceResult> DeleteTransportAsync(int id)
    {
        var t = await _db.TransportOptions.AsNoTracking().FirstOrDefaultAsync(x => x.TransportId == id);
        if (t == null) return ServiceResult.Fail("Transport option not found.");

        var trips = await _db.Trips.CountAsync(x => x.TransportId == id);
        if (trips > 0)
            return ServiceResult.Fail($"This option is used by {trips} {(trips == 1 ? "trip" : "trips")}, so it can't be deleted.");

        try
        {
            await _db.TransportOptions.Where(x => x.TransportId == id).ExecuteDeleteAsync();
            return ServiceResult.Ok("Transport option deleted.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Deleting transport {Id} failed", id);
            return ServiceResult.Fail("We could not delete that option. Please try again.");
        }
    }

    // ------------------------------------------------------------------
    // Attractions
    // ------------------------------------------------------------------
    public async Task<PagedList<AttractionRow>> GetAttractionsAsync(ListQuery query)
    {
        IQueryable<Attraction> q = _db.Attractions.AsNoTracking();
        if (query.DestinationId.HasValue) q = q.Where(a => a.DestinationId == query.DestinationId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(a => a.Name.Contains(s) || a.Destination.Name.Contains(s) || (a.Category != null && a.Category.Contains(s)));
        }

        var desc = query.Desc;
        q = query.Sort switch
        {
            "name" => Order(q, a => a.Name, desc),
            "category" => Order(q, a => a.Category, desc),
            "fee" => Order(q, a => a.EntryFee, desc),
            _ => Order(q, a => a.Destination.Name, desc)
        };

        var rows = q.Select(a => new AttractionRow
        {
            Id = a.AttractionId,
            DestinationId = a.DestinationId,
            DestinationName = a.Destination.Name,
            Name = a.Name,
            Category = a.Category,
            EntryFee = a.EntryFee,
            Description = a.Description,
            ItineraryCount = _db.ItineraryItems.Count(i => i.AttractionId == a.AttractionId)
        });
        return await PageAsync(rows, query);
    }

    public async Task<ServiceResult> SaveAttractionAsync(AttractionForm f)
    {
        if (!await _db.Destinations.AnyAsync(d => d.DestinationId == f.DestinationId))
            return ServiceResult.Fail("Choose a valid destination.");

        var name = f.Name.Trim();
        if (await _db.Attractions.AnyAsync(a => a.DestinationId == f.DestinationId && a.Name == name && a.AttractionId != f.Id))
            return ServiceResult.Fail("This destination already has an attraction with that name.");

        Attraction a;
        if (f.Id == 0)
        {
            a = new Attraction();
            _db.Attractions.Add(a);
        }
        else
        {
            var existing = await _db.Attractions.FirstOrDefaultAsync(x => x.AttractionId == f.Id);
            if (existing == null) return ServiceResult.Fail("Attraction not found.");
            if (existing.DestinationId != f.DestinationId && await _db.ItineraryItems.AnyAsync(i => i.AttractionId == f.Id))
                return ServiceResult.Fail("This attraction is in existing itineraries, so it can't be moved to another destination.");
            a = existing;
        }

        a.DestinationId = f.DestinationId;
        a.Name = name;
        a.Category = Clean(f.Category);
        a.EntryFee = f.EntryFee;
        a.Description = Clean(f.Description);

        return await SaveAsync(f.Id == 0 ? $"{name} added." : $"{name} updated.");
    }

    public async Task<ServiceResult> DeleteAttractionAsync(int id)
    {
        var a = await _db.Attractions.AsNoTracking().FirstOrDefaultAsync(x => x.AttractionId == id);
        if (a == null) return ServiceResult.Fail("Attraction not found.");

        var used = await _db.ItineraryItems.CountAsync(i => i.AttractionId == id);
        if (used > 0)
            return ServiceResult.Fail($"{a.Name} is in {used} {(used == 1 ? "itinerary" : "itineraries")}, so it can't be deleted.");

        try
        {
            await _db.Attractions.Where(x => x.AttractionId == id).ExecuteDeleteAsync();
            return ServiceResult.Ok($"{a.Name} deleted.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Deleting attraction {Id} failed", id);
            return ServiceResult.Fail("We could not delete that attraction. Please try again.");
        }
    }

    // ------------------------------------------------------------------
    // Users (read-only)
    // ------------------------------------------------------------------
    public async Task<PagedList<UserRow>> GetUsersAsync(ListQuery query)
    {
        var adminRoleId = await _db.Roles.Where(r => r.Name == Roles.Admin).Select(r => r.Id).FirstOrDefaultAsync();
        var adminIds = adminRoleId == null
            ? new List<string>()
            : await _db.UserRoles.Where(ur => ur.RoleId == adminRoleId).Select(ur => ur.UserId).ToListAsync();

        IQueryable<AppUser> q = _db.AppUsers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(u => u.FullName.Contains(s) || u.Email.Contains(s) || (u.Phone != null && u.Phone.Contains(s)));
        }

        var rows = q.Select(u => new UserRow
        {
            UserId = u.UserId,
            FullName = u.FullName,
            Email = u.Email,
            Phone = u.Phone,
            CreatedAt = u.CreatedAt,
            IsAdmin = adminIds.Contains(u.IdentityUserId),
            TripCount = u.Trips.Count(),
            BookingCount = _db.Bookings.Count(b => b.Trip.UserId == u.UserId)
        });

        var desc = query.Desc;
        rows = query.Sort switch
        {
            "email" => Order(rows, r => r.Email, desc),
            "joined" => Order(rows, r => r.CreatedAt, desc),
            "trips" => Order(rows, r => r.TripCount, desc),
            "bookings" => Order(rows, r => r.BookingCount, desc),
            "role" => Order(rows, r => r.IsAdmin, desc),
            _ => Order(rows, r => r.FullName, desc)
        };
        return await PageAsync(rows, query);
    }

    // ------------------------------------------------------------------
    // Bookings
    // ------------------------------------------------------------------
    private static IQueryable<AdminBookingRow> ToBookingRows(IQueryable<Booking> q) =>
        q.Select(b => new AdminBookingRow
        {
            BookingId = b.BookingId,
            UserName = b.Trip.User.FullName,
            UserEmail = b.Trip.User.Email,
            Destination = b.Trip.Destination.Name,
            StartDate = b.Trip.StartDate,
            EndDate = b.Trip.EndDate,
            TotalAmount = b.TotalAmount,
            PaymentStatus = b.PaymentStatus,
            TripStatus = b.Trip.Status,
            BookingDate = b.BookingDate,
            PaymentReference = b.PaymentReference
        });

    public async Task<PagedList<AdminBookingRow>> GetBookingsAsync(ListQuery query)
    {
        IQueryable<Booking> q = _db.Bookings.AsNoTracking();

        switch ((query.Status ?? "").ToLowerInvariant())
        {
            case "paid": q = q.Where(b => b.PaymentStatus == PaymentStatus.Paid); break;
            case "pending": q = q.Where(b => b.PaymentStatus == PaymentStatus.Pending); break;
            case "cancelled":
                q = q.Where(b => b.PaymentStatus == PaymentStatus.Refunded || b.PaymentStatus == PaymentStatus.Cancelled); break;
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            var idPart = s.StartsWith("BK-", StringComparison.OrdinalIgnoreCase) ? s[3..] : s;
            int.TryParse(idPart, out var bookingId);
            q = q.Where(b => b.Trip.Destination.Name.Contains(s) || b.Trip.User.Email.Contains(s)
                             || b.Trip.User.FullName.Contains(s)
                             || (bookingId > 0 && b.BookingId == bookingId)
                             || (b.PaymentReference != null && b.PaymentReference.Contains(s)));
        }

        var rows = ToBookingRows(q);
        var desc = query.Desc;
        rows = query.Sort switch
        {
            "user" => Order(rows, r => r.UserName, desc),
            "destination" => Order(rows, r => r.Destination, desc),
            "start" => Order(rows, r => r.StartDate, desc),
            "amount" => Order(rows, r => r.TotalAmount, desc),
            "status" => Order(rows, r => r.PaymentStatus, desc),
            "id" => Order(rows, r => r.BookingId, desc),
            _ => Order(rows, r => r.BookingDate, query.Sort == null ? true : desc)   // newest first by default
        };
        return await PageAsync(rows, query);
    }

    public async Task<ServiceResult> CancelBookingAsync(int bookingId)
    {
        var b = await _db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.BookingId == bookingId);
        if (b == null) return ServiceResult.Fail("Booking not found.");
        if (b.PaymentStatus is not (PaymentStatus.Paid or PaymentStatus.Pending))
            return ServiceResult.Fail("This booking has already been cancelled.");

        var wasPaid = b.PaymentStatus == PaymentStatus.Paid;
        var reference = "BK-" + bookingId.ToString("D6");

        try
        {
            // @UserId = NULL means an admin cancel (no ownership check)
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC dbo.sp_CancelBooking @BookingId = {bookingId}, @UserId = NULL");
        }
        catch (SqlException ex) when (ex.Number is 50010 or 50011)
        {
            _logger.LogWarning(ex, "Admin cancel rejected for booking {BookingId}", bookingId);
            return ServiceResult.Fail(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Admin cancel of booking {BookingId} failed", bookingId);
            return ServiceResult.Fail("We could not cancel this booking. Please try again.");
        }

        return ServiceResult.Ok(wasPaid
            ? $"{reference} cancelled and refunded ({Money.Inr(b.TotalAmount)})."
            : $"{reference} cancelled.");
    }
}