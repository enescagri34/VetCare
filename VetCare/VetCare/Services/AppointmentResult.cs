namespace VetCare.Services
{
    public record AppointmentResult(
        bool Success,
        string? Error = null,
        int? AppointmentId = null);
}