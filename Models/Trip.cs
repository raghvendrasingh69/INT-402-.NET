using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace STM.Models;

public class Trip
{
    public int TripId { get; set; }
    public int UserId { get; set; }
    public int DestinationId { get; set; }
    public int? HotelId { get; set; }
    public int? TransportId { get; set; }

    [DataType(DataType.Date)]
    public DateTime StartDate { get; set; }

    [DataType(DataType.Date)]
    public DateTime EndDate { get; set; }

    [Column(TypeName = "decimal(12,2)"), Range(0, 100000000)]
    public decimal Budget { get; set; }

    public bool IsRoundTrip { get; set; } = true;

    [Required, StringLength(20)]
    public string Status { get; set; } = TripStatus.Planned;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped] public int Days => (EndDate.Date - StartDate.Date).Days + 1;
    [NotMapped] public int Nights => Math.Max(Days - 1, 0);

    public AppUser User { get; set; } = null!;
    public Destination Destination { get; set; } = null!;
    public Hotel? Hotel { get; set; }
    public TransportOption? Transport { get; set; }
    public Booking? Booking { get; set; }
    public ICollection<ItineraryItem> ItineraryItems { get; set; } = new List<ItineraryItem>();
    public ICollection<Expense> Expenses { get; set; } = new List<Expense>();
}