using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using STM.Models;

namespace STM.ViewModels;

/// <summary>Simulated payment form. These values are validated but never stored or logged.</summary>
public class PaymentFormViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Enter the name on the card.")]
    [StringLength(80, ErrorMessage = "The name is too long.")]
    [Display(Name = "Name on card")]
    public string CardName { get; set; } = "";

    [Required(ErrorMessage = "Enter your card number.")]
    [Display(Name = "Card number")]
    public string CardNumber { get; set; } = "";

    [Required(ErrorMessage = "Enter the expiry date.")]
    [RegularExpression(@"^(0[1-9]|1[0-2])\s*/\s*\d{2}$", ErrorMessage = "Use the format MM/YY.")]
    [Display(Name = "Expiry (MM/YY)")]
    public string Expiry { get; set; } = "";

    [Required(ErrorMessage = "Enter the security code.")]
    [RegularExpression(@"^\d{3,4}$", ErrorMessage = "Enter the 3 or 4 digit code.")]
    [Display(Name = "Security code (CVV)")]
    public string Cvv { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var cleaned = (CardNumber ?? "").Replace(" ", "").Replace("-", "");
        if (cleaned.Length > 0 &&
            (cleaned.Any(ch => !char.IsDigit(ch)) || cleaned.Length < 13 || cleaned.Length > 19 || !PassesLuhn(cleaned)))
        {
            yield return new ValidationResult("Enter a valid card number.", new[] { nameof(CardNumber) });
        }

        var m = Regex.Match(Expiry ?? "", @"^(0[1-9]|1[0-2])\s*/\s*(\d{2})$");
        if (m.Success)
        {
            var month = int.Parse(m.Groups[1].Value);
            var year = 2000 + int.Parse(m.Groups[2].Value);
            var firstDayAfterExpiry = new DateTime(year, month, 1).AddMonths(1);
            if (DateTime.Today >= firstDayAfterExpiry)
                yield return new ValidationResult("This card has expired.", new[] { nameof(Expiry) });
        }
    }

    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt) { d *= 2; if (d > 9) d -= 9; }
            sum += d;
            doubleIt = !doubleIt;
        }
        return sum % 10 == 0;
    }
}

public class BookingReviewViewModel
{
    public CostSummaryViewModel Summary { get; set; } = new();
    public List<ItineraryDayViewModel> Days { get; set; } = new();     // only days that have visits

    public int? PendingBookingId { get; set; }
    public int? PaidBookingId { get; set; }

    public bool NeedsHotel { get; set; }
    public bool NeedsTransport { get; set; }
    public bool StartDatePassed { get; set; }

    public bool CanPay => Summary.CanEdit && !NeedsHotel && !NeedsTransport && !StartDatePassed;

    public PaymentFormViewModel Payment { get; set; } = new();
}

public class BookingSuccessViewModel
{
    public UserBookingRow Row { get; set; } = new();
    public int Visits { get; set; }
}

public class MyBookingsViewModel
{
    public List<UserBookingRow> Bookings { get; set; } = new();
    public string Filter { get; set; } = "all";
    public int CountAll { get; set; }
    public int CountPaid { get; set; }
    public int CountPending { get; set; }
    public int CountCancelled { get; set; }     // Refunded + Cancelled
}