using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Routing;
using STM.Models;

namespace STM.ViewModels;

// ---------------- Lists, search, sort, paging ----------------
public class ListQuery
{
    public string? Search { get; set; }
    public string? Sort { get; set; }
    public string? Dir { get; set; }
    public int Page { get; set; } = 1;
    public int? DestinationId { get; set; }
    public string? Status { get; set; }

    public bool Desc => string.Equals(Dir, "desc", StringComparison.OrdinalIgnoreCase);

    public RouteValueDictionary ToRoute(int? page = null, string? sort = null, string? dir = null)
    {
        var d = new RouteValueDictionary();
        if (!string.IsNullOrWhiteSpace(Search)) d["Search"] = Search;
        var s = sort ?? Sort; if (!string.IsNullOrWhiteSpace(s)) d["Sort"] = s;
        var r = dir ?? Dir; if (!string.IsNullOrWhiteSpace(r)) d["Dir"] = r;
        if (DestinationId.HasValue) d["DestinationId"] = DestinationId.Value;
        if (!string.IsNullOrWhiteSpace(Status)) d["Status"] = Status;
        d["Page"] = page ?? Page;
        return d;
    }
}

public class PagedList<T>
{
    public List<T> Items { get; set; } = new();
    public ListQuery Query { get; set; } = new();
    public int Total { get; set; }
    public int PageSize { get; set; } = 10;
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    public int From => Total == 0 ? 0 : (Query.Page - 1) * PageSize + 1;
    public int To => Math.Min(Total, Query.Page * PageSize);
}

public class SelectOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class AdminListPage<T>
{
    public PagedList<T> List { get; set; } = new();
    public List<SelectOption> Destinations { get; set; } = new();
    public List<Interest> Interests { get; set; } = new();
}

public class SortHeader
{
    public SortHeader(string label, string column, ListQuery query, string action, string? cssClass = null)
    { Label = label; Column = column; Query = query; Action = action; CssClass = cssClass; }
    public string Label { get; }
    public string Column { get; }
    public ListQuery Query { get; }
    public string Action { get; }
    public string? CssClass { get; }
}

public class PagerModel
{
    public PagerModel(string action, ListQuery query, int totalPages, int total, int from, int to)
    { Action = action; Query = query; TotalPages = totalPages; Total = total; From = from; To = to; }
    public string Action { get; }
    public ListQuery Query { get; }
    public int TotalPages { get; }
    public int Total { get; }
    public int From { get; }
    public int To { get; }
}

public class ToolbarModel
{
    public ToolbarModel(string action, ListQuery query, string placeholder,
        List<SelectOption>? destinations = null, string? addTarget = null, string? addLabel = null, bool showStatus = false)
    { Action = action; Query = query; Placeholder = placeholder; Destinations = destinations; AddTarget = addTarget; AddLabel = addLabel; ShowStatus = showStatus; }
    public string Action { get; }
    public ListQuery Query { get; }
    public string Placeholder { get; }
    public List<SelectOption>? Destinations { get; }
    public string? AddTarget { get; }
    public string? AddLabel { get; }
    public bool ShowStatus { get; }
}

// ---------------- Rows (property names match the form field names, so edit modals can fill themselves) ----------------
public class DestinationRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? State { get; set; }
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal AvgDailyCost { get; set; }
    public decimal DailyFoodCost { get; set; }
    public string? BestSeason { get; set; }
    public List<int> InterestIds { get; set; } = new();
    public int HotelCount { get; set; }
    public int TransportCount { get; set; }
    public int AttractionCount { get; set; }
    public int TripCount { get; set; }
}

public class HotelRow
{
    public int Id { get; set; }
    public int DestinationId { get; set; }
    public string DestinationName { get; set; } = "";
    public string Name { get; set; } = "";
    public int Stars { get; set; }
    public decimal Rating { get; set; }
    public decimal PricePerNight { get; set; }
    public string? Category { get; set; }
    public string? ImageUrl { get; set; }
    public int TripCount { get; set; }
}

public class TransportRow
{
    public int Id { get; set; }
    public int DestinationId { get; set; }
    public string DestinationName { get; set; } = "";
    public string OriginCity { get; set; } = "";
    public string Mode { get; set; } = "";
    public string? Provider { get; set; }
    public decimal Cost { get; set; }
    public decimal DurationHours { get; set; }
    public int TripCount { get; set; }
}

public class AttractionRow
{
    public int Id { get; set; }
    public int DestinationId { get; set; }
    public string DestinationName { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Category { get; set; }
    public decimal EntryFee { get; set; }
    public string? Description { get; set; }
    public int ItineraryCount { get; set; }
}

public class UserRow
{
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsAdmin { get; set; }
    public int TripCount { get; set; }
    public int BookingCount { get; set; }
}

public class AdminBookingRow
{
    public int BookingId { get; set; }
    public string Reference => "BK-" + BookingId.ToString("D6");
    public string UserName { get; set; } = "";
    public string UserEmail { get; set; } = "";
    public string Destination { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string PaymentStatus { get; set; } = "";
    public string TripStatus { get; set; } = "";
    public DateTime BookingDate { get; set; }
    public string? PaymentReference { get; set; }
    public bool CanCancel => PaymentStatus is Models.PaymentStatus.Paid or Models.PaymentStatus.Pending;
}

// ---------------- Dashboard ----------------
public class TopDestinationRow
{
    public string Name { get; set; } = "";
    public int Bookings { get; set; }
    public decimal Revenue { get; set; }
}

public class DashboardViewModel
{
    public int TotalBookings { get; set; }
    public int PaidBookings { get; set; }
    public int PendingBookings { get; set; }
    public int CancelledBookings { get; set; }
    public decimal Revenue { get; set; }
    public int Users { get; set; }
    public int Destinations { get; set; }
    public List<TopDestinationRow> Top { get; set; } = new();
    public List<AdminBookingRow> Recent { get; set; } = new();
}

// ---------------- Forms (posted from the modals) ----------------
public class DestinationForm
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Enter a destination name."), StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(100)] public string? State { get; set; }
    public string? Description { get; set; }

    [StringLength(300), RegularExpression(@"^(/|https?://).*$", ErrorMessage = "The image must start with / or http(s)://.")]
    public string? ImageUrl { get; set; }

    [Range(0, 1000000, ErrorMessage = "Average daily cost must be between 0 and 1,000,000.")]
    public decimal AvgDailyCost { get; set; }

    [Range(0, 1000000, ErrorMessage = "Daily food cost must be between 0 and 1,000,000.")]
    public decimal DailyFoodCost { get; set; }

    [StringLength(50)] public string? BestSeason { get; set; }
    public List<int> InterestIds { get; set; } = new();
}

public class HotelForm
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a destination.")]
    public int DestinationId { get; set; }

    [Required(ErrorMessage = "Enter a hotel name."), StringLength(150)]
    public string Name { get; set; } = "";

    [Range(1, 5, ErrorMessage = "Stars must be between 1 and 5.")]
    public int Stars { get; set; } = 3;

    [Range(0, 5, ErrorMessage = "Rating must be between 0 and 5.")]
    public decimal Rating { get; set; }

    [Range(0, 1000000, ErrorMessage = "Price per night must be between 0 and 1,000,000.")]
    public decimal PricePerNight { get; set; }

    [RegularExpression("^(Budget|Standard|Luxury)$", ErrorMessage = "Category must be Budget, Standard or Luxury.")]
    public string? Category { get; set; }

    [StringLength(300), RegularExpression(@"^(/|https?://).*$", ErrorMessage = "The image must start with / or http(s)://.")]
    public string? ImageUrl { get; set; }
}

public class TransportForm
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a destination.")]
    public int DestinationId { get; set; }

    [Required(ErrorMessage = "Enter the start city."), StringLength(100)]
    public string OriginCity { get; set; } = "Ludhiana";

    [Required(ErrorMessage = "Choose a mode."), RegularExpression("^(Flight|Train|Bus|Car)$", ErrorMessage = "Mode must be Flight, Train, Bus or Car.")]
    public string Mode { get; set; } = "Bus";

    [StringLength(100)] public string? Provider { get; set; }

    [Range(0, 1000000, ErrorMessage = "Cost must be between 0 and 1,000,000.")]
    public decimal Cost { get; set; }

    [Range(0, 200, ErrorMessage = "Duration must be between 0 and 200 hours.")]
    public decimal DurationHours { get; set; }
}

public class AttractionForm
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a destination.")]
    public int DestinationId { get; set; }

    [Required(ErrorMessage = "Enter an attraction name."), StringLength(150)]
    public string Name { get; set; } = "";

    [StringLength(50)] public string? Category { get; set; }

    [Range(0, 1000000, ErrorMessage = "Entry fee must be between 0 and 1,000,000.")]
    public decimal EntryFee { get; set; }

    public string? Description { get; set; }
}