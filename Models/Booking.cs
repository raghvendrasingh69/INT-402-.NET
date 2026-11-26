using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace STM.Models;

public class Booking
{
    public int BookingId { get; set; }
    public int TripId { get; set; }

    public DateTime BookingDate { get; set; } = DateTime.UtcNow;

    [Column(TypeName = "decimal(12,2)")]
    public decimal TotalAmount { get; set; }

    [Required, StringLength(20)]
    public string PaymentStatus { get; set; } = "Pending";

    [StringLength(50)]
    public string? PaymentReference { get; set; }

    public Trip Trip { get; set; } = null!;
}