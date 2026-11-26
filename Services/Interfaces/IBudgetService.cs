using STM.ViewModels;

namespace STM.Services.Interfaces;

public interface IBudgetService
{
    /// <summary>Builds the cost summary and (for Planned trips) stores the estimate in Expenses.</summary>
    Task<CostSummaryViewModel?> GetSummaryAsync(int tripId, string identityUserId, bool? includeMisc);

    Task<ServiceResult> UseHotelAsync(int tripId, int hotelId, string identityUserId);
    Task<ServiceResult> UseTransportAsync(int tripId, int transportId, string identityUserId);
}