using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace STM.Models;

public class Hotel
{
    public int HotelId { get; set; }
    public int DestinationId { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = null!;

    [Range(1, 5)]
    public byte Stars { get; set; }

    [Column(TypeName = "decimal(3,1)"), Range(0, 5)]
    public decimal Rating { get; set; }

    [Column(TypeName = "decimal(12,2)"), Range(0, 1000000)]
    public decimal PricePerNight { get; set; }

    [StringLength(50)]
    public string? Category { get; set; }

    [StringLength(300)]
    public string? ImageUrl { get; set; }

    public Destination Destination { get; set; } = null!;
}