using System.ComponentModel.DataAnnotations;
namespace STM.Models;

public class ItineraryItem
{
    public int ItemId { get; set; }
    public int TripId { get; set; }
    public int AttractionId { get; set; }

    [Range(1, 60)]
    public int DayNumber { get; set; }

    public int SortOrder { get; set; }

    [DataType(DataType.Time)]
    public TimeSpan StartTime { get; set; }

    public Trip Trip { get; set; } = null!;
    public Attraction Attraction { get; set; } = null!;
}