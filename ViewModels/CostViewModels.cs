using STM.Models;

namespace STM.ViewModels;

public class CostLineViewModel
{
    public string Category { get; set; } = "";
    public string Label { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Color { get; set; } = "";
    public decimal Amount { get; set; }
}

public class AlternativeViewModel
{
    public string Kind { get; set; } = "";      // Hotel, Transport, Attraction, Buffer
    public int? Id { get; set; }
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public decimal Saving { get; set; }
    public bool FixesBudget { get; set; }
}

public class CostSummaryViewModel
{
    public int TripId { get; set; }
    public int DestinationId { get; set; }
    public string DestinationName { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int Days { get; set; }
    public int Nights => Math.Max(Days - 1, 0);
    public decimal Budget { get; set; }
    public bool RoundTrip { get; set; }
    public string Status { get; set; } = TripStatus.Planned;
    public bool CanEdit => Status == TripStatus.Planned;

    public Hotel? Hotel { get; set; }
    public TransportOption? Transport { get; set; }
    public int VisitCount { get; set; }

    public CostBreakdown Cost { get; set; } = new();
    public bool IncludeMisc { get; set; }
    public List<CostLineViewModel> Lines { get; set; } = new();
    public List<AlternativeViewModel> Alternatives { get; set; } = new();
    public bool SaveFailed { get; set; }
}