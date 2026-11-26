using Microsoft.EntityFrameworkCore;
using STM.Data;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Services;

public class RecommendationService : IRecommendationService
{
    private readonly AppDbContext _db;
    private readonly ILogger<RecommendationService> _logger;

    public RecommendationService(AppDbContext db, ILogger<RecommendationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public Task<List<Interest>> GetInterestsAsync() =>
        _db.Interests.AsNoTracking().OrderBy(i => i.InterestId).ToListAsync();

    public async Task<List<string>> GetStartCitiesAsync()
    {
        var cities = await _db.TransportOptions.AsNoTracking()
            .Select(t => t.OriginCity).Distinct().OrderBy(c => c).ToListAsync();
        if (cities.Count == 0) cities.Add("Ludhiana");
        return cities;
    }

    public async Task<RecommendationsPageViewModel> GetRecommendationsAsync(TripPreferencesViewModel p)
    {
        var days = p.EffectiveDays;
        var budget = p.Budget ?? 0m;
        var ids = p.InterestIds.Distinct().ToList();

        var page = new RecommendationsPageViewModel { Preferences = p };

        var interests = await GetInterestsAsync();
        page.SelectedInterests = interests.Where(i => ids.Contains(i.InterestId)).ToList();

        var cheapest = await _db.Destinations.AsNoTracking().MinAsync(d => (decimal?)d.AvgDailyCost);
        page.CheapestEstimate = cheapest.HasValue ? cheapest.Value * Math.Max(days, 1) : null;

        if (budget <= 0 || days < 1) return page;

        var idCsv = string.Join(',', ids);
        var rows = await _db.Database
            .SqlQuery<RecommendationRow>(
                $"EXEC dbo.sp_RecommendDestinations @Budget = {budget}, @Days = {days}, @InterestIds = {idCsv}")
            .ToListAsync();

        page.TotalBeforeFilters = rows.Count;

        IEnumerable<RecommendationRow> q = rows;
        if (p.OnlyMatching && ids.Count > 0) q = q.Where(r => r.MatchScore > 0);
        if (p.MaxCost.HasValue && p.MaxCost > 0) q = q.Where(r => r.EstimatedCost <= p.MaxCost);

        q = p.Sort switch
        {
            "cost_asc" => q.OrderBy(r => r.EstimatedCost).ThenByDescending(r => r.MatchScore),
            "cost_desc" => q.OrderByDescending(r => r.EstimatedCost).ThenByDescending(r => r.MatchScore),
            "name" => q.OrderBy(r => r.Name),
            _ => q.OrderByDescending(r => r.MatchScore).ThenBy(r => r.AvgDailyCost)
        };

        page.Destinations = q.Select(r => new DestinationCardViewModel
        {
            DestinationId = r.DestinationId,
            Name = r.Name,
            State = r.State,
            ImageUrl = r.ImageUrl,
            BestSeason = r.BestSeason,
            AvgDailyCost = r.AvgDailyCost,
            EstimatedCost = r.EstimatedCost,
            MatchPercent = r.MatchPercent,
            ShowMatch = r.SelectedCount > 0,
            ShowEstimate = true,
            Days = days,
            Budget = p.Budget,
            StartCity = p.StartCity,
            StartDate = p.StartDate
        }).ToList();

        return page;
    }

    public Task<List<DestinationCardViewModel>> GetPopularAsync(int count) =>
        _db.Destinations.AsNoTracking()
            .OrderByDescending(d => _db.Bookings.Count(b =>
                b.PaymentStatus == PaymentStatus.Paid && b.Trip.DestinationId == d.DestinationId))
            .ThenBy(d => d.Name)
            .Take(count)
            .Select(d => new DestinationCardViewModel
            {
                DestinationId = d.DestinationId,
                Name = d.Name,
                State = d.State,
                ImageUrl = d.ImageUrl,
                BestSeason = d.BestSeason,
                AvgDailyCost = d.AvgDailyCost,
                ShowMatch = false,
                ShowEstimate = false
            })
            .ToListAsync();
}