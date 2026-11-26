namespace STM.Models;

public class DestinationInterest
{
    public int DestinationId { get; set; }
    public Destination Destination { get; set; } = null!;
    public int InterestId { get; set; }
    public Interest Interest { get; set; } = null!;
}