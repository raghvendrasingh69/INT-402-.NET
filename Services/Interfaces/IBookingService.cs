using STM.ViewModels;

namespace STM.Services.Interfaces;

public interface IBookingService
{
    Task<BookingReviewViewModel?> GetReviewAsync(int tripId, string identityUserId);
    Task<PaymentResult> PayAsync(int tripId, PaymentFormViewModel payment, string identityUserId);
    Task<BookingSuccessViewModel?> GetSuccessAsync(int bookingId, string identityUserId);
    Task<MyBookingsViewModel> GetMyBookingsAsync(string identityUserId, string? status);
    Task<ServiceResult> CancelAsync(int bookingId, string identityUserId);
}