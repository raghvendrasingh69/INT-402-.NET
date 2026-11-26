using System.ComponentModel.DataAnnotations;
namespace STM.Models;

public class AppUser
{
    public int UserId { get; set; }

    [Required, StringLength(450)]
    public string IdentityUserId { get; set; } = null!;

    [Required, StringLength(100)]
    public string FullName { get; set; } = null!;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = null!;

    [Phone, StringLength(20)]
    public string? Phone { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Trip> Trips { get; set; } = new List<Trip>();
}