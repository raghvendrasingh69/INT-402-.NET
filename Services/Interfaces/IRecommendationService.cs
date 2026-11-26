using STM.Models;
using STM.ViewModels;

namespace STM.Services.Interfaces;

public interface IRecommendationService
{
    Task<List<Interest>> GetInterestsAsync();
    Task<List<string>> GetStartCitiesAsync();
    Task<RecommendationsPageViewModel> GetRecommendationsAsync(TripPreferencesViewModel prefs);
    Task<List<DestinationCardViewModel>> GetPopularAsync(int count);
}