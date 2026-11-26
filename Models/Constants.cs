namespace STM.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";
}

public static class TripStatus
{
    public const string Planned = "Planned";
    public const string Booked = "Booked";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
}

public static class PaymentStatus
{
    public const string Pending = "Pending";
    public const string Paid = "Paid";
    public const string Refunded = "Refunded";
    public const string Cancelled = "Cancelled";
}

public static class TransportMode
{
    public const string Flight = "Flight";
    public const string Train = "Train";
    public const string Bus = "Bus";
    public const string Car = "Car";
    public static readonly string[] All = { Flight, Train, Bus, Car };
}

public static class ExpenseCategory
{
    public const string Hotel = "Hotel";
    public const string Transport = "Transport";
    public const string Attractions = "Attractions";
    public const string Food = "Food";
    public const string Misc = "Misc";
}