using STM.Models;
using STM.ViewModels;

namespace STM.Services.Interfaces;

public interface IAdminService
{
    Task<DashboardViewModel> GetDashboardAsync();
    Task<List<SelectOption>> GetDestinationOptionsAsync();
    Task<List<Interest>> GetInterestsAsync();

    Task<PagedList<DestinationRow>> GetDestinationsAsync(ListQuery query);
    Task<ServiceResult> SaveDestinationAsync(DestinationForm form);
    Task<ServiceResult> DeleteDestinationAsync(int id);

    Task<PagedList<HotelRow>> GetHotelsAsync(ListQuery query);
    Task<ServiceResult> SaveHotelAsync(HotelForm form);
    Task<ServiceResult> DeleteHotelAsync(int id);

    Task<PagedList<TransportRow>> GetTransportAsync(ListQuery query);
    Task<ServiceResult> SaveTransportAsync(TransportForm form);
    Task<ServiceResult> DeleteTransportAsync(int id);

    Task<PagedList<AttractionRow>> GetAttractionsAsync(ListQuery query);
    Task<ServiceResult> SaveAttractionAsync(AttractionForm form);
    Task<ServiceResult> DeleteAttractionAsync(int id);

    Task<PagedList<UserRow>> GetUsersAsync(ListQuery query);
    Task<PagedList<AdminBookingRow>> GetBookingsAsync(ListQuery query);
    Task<ServiceResult> CancelBookingAsync(int bookingId);
}