using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace STM.Models;

public class Destination
{
    public int DestinationId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = null!;

    [StringLength(100)]
    public string? State { get; set; }

    public string? Description { get; set; }

    [StringLength(300)]
    public string? ImageUrl { get; set; }

    [Column(TypeName = "decimal(12,2)"), Range(0, 1000000)]
    public decimal AvgDailyCost { get; set; }

    [Column(TypeName = "decimal(12,2)"), Range(0, 1000000)]
    public decimal DailyFoodCost { get; set; }

    [StringLength(50)]
    public string? BestSeason { get; set; }

    public ICollection<DestinationInterest> DestinationInterests { get; set; } = new List<DestinationInterest>();
    public ICollection<Hotel> Hotels { get; set; } = new List<Hotel>();
    public ICollection<TransportOption> TransportOptions { get; set; } = new List<TransportOption>();
    public ICollection<Attraction> Attractions { get; set; } = new List<Attraction>();
}