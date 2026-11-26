using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace STM.Models;

public class Expense
{
    public int ExpenseId { get; set; }
    public int TripId { get; set; }

    [Required, StringLength(20)]
    public string Category { get; set; } = null!;

    [Column(TypeName = "decimal(12,2)")]
    public decimal Amount { get; set; }

    public Trip Trip { get; set; } = null!;
}