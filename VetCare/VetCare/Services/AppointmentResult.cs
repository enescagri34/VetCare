namespace VetCare.Services;

public enum AppointmentError
{
    None, InvalidInput, Forbidden, NotFound, SlotUnavailable, InvalidTransition, ConcurrentChange, StorageFailure
}

public record AppointmentResult(bool Success, string? Error = null,
    int? AppointmentId = null, AppointmentError Code = AppointmentError.None,
    DTOs.AppointmentDetailDto? Created = null);

public record AppointmentSlot(int VeterinarianId, DateTime StartTime, DateTime EndTime);

public record BookingInfo(string ServiceName, string VeterinarianName, int DurationMinutes, decimal Price);
