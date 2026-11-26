using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace STM.Models;

public class TransportOption
{
    public int TransportId { get; set; }
    public int DestinationId { get; set; }

    [Required, StringLength(100)]
    public string OriginCity { get; set; } = "Ludhiana";

    [Required, StringLength(20)]
    public string Mode { get; set; } = TransportMode.Bus;

    [StringLength(100)]
    public string? Provider { get; set; }

    [Column(TypeName = "decimal(12,2)"), Range(0, 1000000)]
    public decimal Cost { get; set; }

    [Column(TypeName = "decimal(5,1)"), Range(0, 200)]
    public decimal DurationHours { get; set; }

    public Destination Destination { get; set; } = null!;
}