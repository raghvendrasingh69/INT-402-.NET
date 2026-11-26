using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace STM.Models;

public class Attraction
{
    public int AttractionId { get; set; }
    public int DestinationId { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = null!;

    [StringLength(50)]
    public string? Category { get; set; }

    [Column(TypeName = "decimal(12,2)"), Range(0, 1000000)]
    public decimal EntryFee { get; set; }

    public string? Description { get; set; }

    public Destination Destination { get; set; } = null!;
}