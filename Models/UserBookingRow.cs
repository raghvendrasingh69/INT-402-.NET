using System.ComponentModel.DataAnnotations.Schema;

namespace STM.Models;

/// <summary>One row of dbo.vw_UserBookings (keyless, read-only).</summary>
public class UserBookingRow
{
    public int BookingId { get; set; }
    public int TripId { get; set; }
    public int UserId { get; set; }
    public string DestinationName { get; set; } = "";
    public string? DestinationImage { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? HotelName { get; set; }
    public string? TransportMode { get; set; }

    [Column(TypeName = "decimal(12,2)")]
    public decimal TotalAmount { get; set; }

    public string PaymentStatus { get; set; } = "";
    public string TripStatus { get; set; } = "";
    public DateTime BookingDate { get; set; }
    public string? PaymentReference { get; set; }

    [NotMapped] public string Reference => "BK-" + BookingId.ToString("D6");
    [NotMapped] public int Days => (EndDate.Date - StartDate.Date).Days + 1;
    [NotMapped]
    public bool CanCancel =>
        PaymentStatus == STM.Models.PaymentStatus.Pending ||
        (PaymentStatus == STM.Models.PaymentStatus.Paid && StartDate.Date >= DateTime.Today);
}