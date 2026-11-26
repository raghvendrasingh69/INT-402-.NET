using STM.Models;

namespace STM.ViewModels;

public class ItineraryItemViewModel
{
    public int ItemId { get; set; }
    public int AttractionId { get; set; }
    public string Name { get; set; } = "";
    public string? Category { get; set; }
    public string? Description { get; set; }
    public decimal EntryFee { get; set; }
    public int DayNumber { get; set; }
    public int SortOrder { get; set; }
    public TimeSpan StartTime { get; set; }
    public string TimeText => StartTime.ToString(@"hh\:mm");
}

public class ItineraryDayViewModel
{
    public int DayNumber { get; set; }
    public DateTime Date { get; set; }
    public List<ItineraryItemViewModel> Items { get; set; } = new();
    public decimal Fees => Items.Sum(i => i.EntryFee);
}

public class ItineraryPageViewModel
{
    public int TripId { get; set; }
    public int DestinationId { get; set; }
    public string DestinationName { get; set; } = "";
    public int TotalDays { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal Budget { get; set; }
    public bool RoundTrip { get; set; }
    public string Status { get; set; } = TripStatus.Planned;
    public bool CanEdit => Status == TripStatus.Planned;

    public List<ItineraryDayViewModel> Days { get; set; } = new();
    public List<Attraction> Available { get; set; } = new();

    public int ItemCount => Days.Sum(d => d.Items.Count);
    public decimal TotalFees => Days.Sum(d => d.Fees);
}