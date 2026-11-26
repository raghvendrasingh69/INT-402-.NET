using STM.Models;
using STM.ViewModels;

namespace STM.Services;

/// <summary>The one place that holds the trip cost rules.</summary>
public static class CostCalculator
{
    public const decimal MiscRate = 0.10m;

    public static CostBreakdown Calculate(int days, Hotel? hotel, TransportOption? transport, bool roundTrip,
        decimal attractionFees, decimal dailyFood, decimal? budget, bool includeMisc)
    {
        var nights = Math.Max(days - 1, 0);

        var cost = new CostBreakdown
        {
            Hotel = hotel != null ? hotel.PricePerNight * nights : 0m,
            Transport = transport != null ? transport.Cost * (roundTrip ? 2 : 1) : 0m,
            Attractions = attractionFees,
            Food = dailyFood * (nights + 1),
            Budget = budget
        };

        cost.Misc = includeMisc
            ? Math.Round(cost.Subtotal * MiscRate, 2, MidpointRounding.AwayFromZero)   // same rounding as SQL ROUND
            : 0m;
        return cost;
    }
}