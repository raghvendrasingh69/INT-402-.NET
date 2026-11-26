namespace STM.Services;

public sealed record PaymentResult(bool Success, string Message, int? BookingId);