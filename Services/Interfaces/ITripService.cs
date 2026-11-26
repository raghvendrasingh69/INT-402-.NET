using STM.ViewModels;

namespace STM.Services.Interfaces;

public interface ITripService
{
    Task<DestinationDetailsViewModel?> GetDetailsAsync(DetailsRequest request, string? identityUserId);

    Task<ServiceResult> SelectHotelAsync(TripContext context, int hotelId, string identityUserId);
    Task<ServiceResult> ClearHotelAsync(int destinationId, string identityUserId);

    Task<ServiceResult> SelectTransportAsync(TripContext context, int transportId, string identityUserId);
    Task<ServiceResult> ClearTransportAsync(int destinationId, string identityUserId);

    Task<(int? TripId, string? Error)> EnsureDraftAsync(TripContext context, string identityUserId);
}