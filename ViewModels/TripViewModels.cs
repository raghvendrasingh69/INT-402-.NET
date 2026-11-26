using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using STM.Models;

namespace STM.ViewModels;

public class TripPreferencesViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Please enter your budget.")]
    [Range(1, 100000000, ErrorMessage = "Budget must be a positive amount.")]
    [Display(Name = "Total budget (Rs.)")]
    public decimal? Budget { get; set; }

    [StringLength(100)]
    [Display(Name = "Start city")]
    public string? StartCity { get; set; } = "Ludhiana";

    [Range(1, 60, ErrorMessage = "Trip length must be between 1 and 60 days.")]
    [Display(Name = "Number of days")]
    public int? Days { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Start date")]
    public DateTime? StartDate { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "End date")]
    public DateTime? EndDate { get; set; }

    public List<int> InterestIds { get; set; } = new();

    public string? Sort { get; set; }
    public decimal? MaxCost { get; set; }
    public bool OnlyMatching { get; set; }

    [BindNever, ValidateNever] public List<Interest> AllInterests { get; set; } = new();
    [BindNever, ValidateNever] public List<string> Cities { get; set; } = new();

    public bool HasDates => StartDate.HasValue && EndDate.HasValue;

    public int EffectiveDays => HasDates
        ? (EndDate!.Value.Date - StartDate!.Value.Date).Days + 1
        : Days ?? 0;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate.HasValue != EndDate.HasValue)
        {
            yield return new ValidationResult(
                "Enter both a start date and an end date, or leave both empty.",
                new[] { nameof(StartDate), nameof(EndDate) });
        }
        else if (StartDate.HasValue && EndDate.HasValue)
        {
            if (EndDate.Value.Date < StartDate.Value.Date)
            {
                yield return new ValidationResult("End date cannot be before the start date.", new[] { nameof(EndDate) });
            }
            else
            {
                if (StartDate.Value.Date < DateTime.Today)
                    yield return new ValidationResult("Start date cannot be in the past.", new[] { nameof(StartDate) });
                if (EffectiveDays > 60)
                    yield return new ValidationResult("Trips can be at most 60 days long.", new[] { nameof(EndDate) });
            }
        }
        else if (!Days.HasValue)
        {
            yield return new ValidationResult("Enter the number of days, or choose your dates.", new[] { nameof(Days) });
        }
    }
}

/// <summary>One row returned by dbo.sp_RecommendDestinations (column names must match).</summary>
public class RecommendationRow
{
    public int DestinationId { get; set; }
    public string Name { get; set; } = "";
    public string? State { get; set; }
    public string? ImageUrl { get; set; }
    public string? BestSeason { get; set; }
    public decimal AvgDailyCost { get; set; }
    public decimal EstimatedCost { get; set; }
    public int MatchScore { get; set; }
    public int SelectedCount { get; set; }
    public int MatchPercent { get; set; }
}

public class DestinationCardViewModel
{
    public int DestinationId { get; set; }
    public string Name { get; set; } = "";
    public string? State { get; set; }
    public string? ImageUrl { get; set; }
    public string? BestSeason { get; set; }
    public decimal AvgDailyCost { get; set; }
    public decimal EstimatedCost { get; set; }
    public int MatchPercent { get; set; }
    public bool ShowMatch { get; set; }
    public bool ShowEstimate { get; set; }
    public int? Days { get; set; }
    public decimal? Budget { get; set; }
    public string? StartCity { get; set; }
    public DateTime? StartDate { get; set; }
}

public class HomeViewModel
{
    public List<Interest> Interests { get; set; } = new();
    public List<string> Cities { get; set; } = new();
    public List<DestinationCardViewModel> Popular { get; set; } = new();
}

public class RecommendationsPageViewModel
{
    public TripPreferencesViewModel Preferences { get; set; } = new();
    public List<DestinationCardViewModel> Destinations { get; set; } = new();
    public List<Interest> SelectedInterests { get; set; } = new();
    public int TotalBeforeFilters { get; set; }
    public decimal? CheapestEstimate { get; set; }
}

// ---------------- Phase 4 ----------------

/// <summary>The trip details that travel with every link and form on the details page.</summary>
public class TripContext
{
    public int DestinationId { get; set; }
    public int? Days { get; set; }
    public decimal? Budget { get; set; }
    public DateTime? StartDate { get; set; }
    public string? StartCity { get; set; }
    public bool? RoundTrip { get; set; }
}

/// <summary>Query string of the details page: the trip context plus the filters.</summary>
public class DetailsRequest : TripContext
{
    public string? Tab { get; set; }

    public decimal? HotelMaxPrice { get; set; }
    public decimal? HotelMinRating { get; set; }
    public int? HotelMinStars { get; set; }
    public string? HotelSort { get; set; }

    public string? TransportMode { get; set; }
    public decimal? TransportMaxCost { get; set; }
    public decimal? TransportMaxHours { get; set; }
    public string? TransportSort { get; set; }
}

public class CostBreakdown
{
    public decimal Hotel { get; set; }
    public decimal Transport { get; set; }
    public decimal Attractions { get; set; }
    public decimal Food { get; set; }
    public decimal Misc { get; set; }
    public decimal? Budget { get; set; }

    public decimal Subtotal => Hotel + Transport + Attractions + Food;
    public decimal Total => Subtotal + Misc;
    public decimal MiscSuggestion => Math.Round(Subtotal * 0.10m, 2, MidpointRounding.AwayFromZero);
    public bool IsOver => Budget.HasValue && Total > Budget.Value;
    public decimal OverBy => IsOver ? Total - Budget!.Value : 0m;
    public decimal Remaining => Budget.HasValue ? Budget.Value - Total : 0m;
    public int PercentUsed => Budget is > 0m ? (int)Math.Min(100, Math.Round(Total * 100 / Budget.Value)) : 0;
}

public class DestinationDetailsViewModel
{
    public Destination Destination { get; set; } = null!;
    public List<Attraction> Attractions { get; set; } = new();
    public List<Interest> Interests { get; set; } = new();

    public List<Hotel> Hotels { get; set; } = new();          // after filters
    public int TotalHotels { get; set; }
    public List<TransportOption> Transports { get; set; } = new();   // after filters
    public int TotalTransports { get; set; }

    public DetailsRequest Filters { get; set; } = new();
    public string ActiveTab { get; set; } = "attractions";

    public int Days { get; set; } = 3;
    public int Nights => Math.Max(Days - 1, 0);
    public decimal? Budget { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate => StartDate?.AddDays(Days - 1);
    public string? StartCity { get; set; }
    public bool RoundTrip { get; set; } = true;

    public Hotel? SelectedHotel { get; set; }
    public TransportOption? SelectedTransport { get; set; }
    public bool IsLoggedIn { get; set; }

    public CostBreakdown Cost { get; set; } = new();
}