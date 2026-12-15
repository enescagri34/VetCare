using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace VetCare.DTOs;

public sealed class LoginRequestDto
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; init; } = "";

    [Required, MaxLength(1024)]
    public string Password { get; init; } = "";
}

public record AccessTokenDto(string TokenType, string AccessToken, int ExpiresIn);

public class PageQuery
{
    [Range(1, int.MaxValue / 100)] public int Page { get; init; } = 1;
    [Range(1, 100)] public int PageSize { get; init; } = 20;
}

public record PageDto<T>(int Page, int PageSize, int TotalCount, int TotalPages, List<T> Items);

public static class Pagination
{
    public static async Task<PageDto<T>> PageAsync<T>(this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var items = await query.Skip((page.Page - 1) * page.PageSize).Take(page.PageSize).ToListAsync(ct);
        return new(page.Page, page.PageSize, count, (int)Math.Ceiling((double)count / page.PageSize), items);
    }
}

public record ClinicDto(int Id, string Name, string Address, string? PhoneNumber, string? Email);
public record ClinicWorkingHourDto(string DayOfWeek, TimeOnly? OpeningTime, TimeOnly? ClosingTime, bool IsClosed);
public record ServiceDto(int Id, int ClinicId, string Name, string? Description, int DurationMinutes,
    decimal Price, bool IsActive);
public record VeterinarianDto(int Id, int ClinicId, string FullName, string? Title);
public record VeterinarianDetailDto(int Id, int ClinicId, string FullName, string? Title, string? Biography,
    List<SpecializationDto> Specializations, List<ServiceDto> Services);
public record SpecializationDto(int Id, string Name, string? Description);
public record VeterinarianAvailabilityDto(DateOnly Date, TimeOnly StartTime, TimeOnly EndTime);
public record AvailableSlotDto(DateTime StartTime, DateTime EndTime);

public record PetDto(int Id, string Name, string Species, string Breed, DateOnly BirthDate, decimal Weight,
    string? Gender);
public record VaccinationRecordDto(string VaccineName, DateOnly VaccinationDate, DateOnly? NextDoseDate,
    string Veterinarian, string? Notes);
public record ExaminationRecordDto(int AppointmentId, DateTime StartTime, string Veterinarian, string Service,
    string Findings, string? Diagnosis, string? Treatment, string? Recommendations, DateOnly? FollowUpDate);
public record HistoryAppointmentDto(int Id, DateTime StartTime, string Service, string Veterinarian, string Status);
public record PlannedCareDto(DateOnly Date, string Description);
public record PetHealthHistoryDto(int PetId, string Name, string Species,
    List<VaccinationRecordDto> Vaccinations, List<ExaminationRecordDto> Examinations,
    List<HistoryAppointmentDto> Appointments, List<PlannedCareDto> Upcoming);

public record AppointmentDto(int Id, int PetId, int VeterinarianId, int ServiceId, DateTime StartTime,
    DateTime EndTime, int DurationMinutes, decimal Price, string Status);
public record AppointmentDetailDto(int Id, int PetId, int VeterinarianId, int ServiceId, DateTime StartTime,
    DateTime EndTime, int DurationMinutes, decimal Price, string Status, string? OwnerNotes,
    string? RejectionReason, DateTime CreatedAt, DateTime? UpdatedAt);

public sealed class CreateAppointmentRequestDto
{
    [Range(1, int.MaxValue)] public int PetId { get; init; }
    [Range(1, int.MaxValue)] public int VeterinarianId { get; init; }
    [Range(1, int.MaxValue)] public int ServiceId { get; init; }
    [Required, RegularExpression(@"^\d{4}-\d\d-\d\dT\d\d:\d\d(:\d\d)?$")]
    public string StartTime { get; init; } = "";
    [StringLength(500)] public string? OwnerNotes { get; init; }

    public bool TryGetLocalTime(out DateTime value) => DateTime.TryParseExact(StartTime,
        ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"], CultureInfo.InvariantCulture,
        DateTimeStyles.None, out value);
}

public sealed class RejectAppointmentRequestDto
{
    [Required, StringLength(500)] public string RejectionReason { get; init; } = "";
}

public sealed class CancelAppointmentRequestDto
{
    [Required, RegularExpression("^(Pending|Approved)$")]
    public string ExpectedStatus { get; init; } = "";
}
