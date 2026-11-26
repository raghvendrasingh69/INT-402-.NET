using STM.ViewModels;

namespace STM.Services.Interfaces;

public interface IItineraryService
{
    Task<ItineraryPageViewModel?> GetAsync(int tripId, string identityUserId);
    Task<ServiceResult> GenerateAsync(int tripId, string identityUserId);
    Task<ServiceResult> AddAsync(int tripId, int attractionId, int dayNumber, TimeSpan? startTime, string identityUserId);
    Task<ServiceResult> UpdateAsync(int itemId, int dayNumber, TimeSpan startTime, string identityUserId);
    Task<ServiceResult> MoveAsync(int itemId, int targetDay, int targetIndex, string identityUserId);
    Task<ServiceResult> DeleteAsync(int itemId, string identityUserId);
}