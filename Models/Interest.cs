using System.ComponentModel.DataAnnotations;
namespace STM.Models;

public class Interest
{
    public int InterestId { get; set; }

    [Required, StringLength(50)]
    public string Name { get; set; } = null!;

    [StringLength(50)]
    public string? IconClass { get; set; }

    public ICollection<DestinationInterest> DestinationInterests { get; set; } = new List<DestinationInterest>();
}