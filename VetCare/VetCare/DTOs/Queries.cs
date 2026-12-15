using System.ComponentModel.DataAnnotations;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.DTOs;

public sealed class ServiceQuery : PageQuery, IValidatableObject
{
    [MaxLength(100)] public string? Search { get; init; }
    [Range(0, 480)] public int? MinDuration { get; init; }
    [Range(0, 480)] public int? MaxDuration { get; init; }
    [Range(typeof(decimal), "0", "1000000")] public decimal? MinPrice { get; init; }
    [Range(typeof(decimal), "0", "1000000")] public decimal? MaxPrice { get; init; }
    public bool? IsActive { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (MinDuration > MaxDuration || MinPrice > MaxPrice)
            yield return new("Alt sınır üst sınırı aşamaz.");
    }
}

public class CalendarQuery : PageQuery, IValidatableObject
{
    public DateOnly? Date { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Date.HasValue && !AppointmentService.IsBookingDate(Date.Value))
            yield return new("Tarih bugün ile 90 gün sonrası arasında olmalıdır.", [nameof(Date)]);
    }
}

public sealed class VeterinarianQuery : CalendarQuery
{
    [Range(1, int.MaxValue)] public int? ServiceId { get; init; }
    [Range(1, int.MaxValue)] public int? SpecializationId { get; init; }
    [MaxLength(100)] public string? Search { get; init; }
}

public sealed class AppointmentQuery : PageQuery, IValidatableObject
{
    public AppointmentStatus? Status { get; init; }
    [Range(1, int.MaxValue)] public int? VeterinarianId { get; init; }
    [Range(1, int.MaxValue)] public int? PetId { get; init; }
    [Range(1, int.MaxValue)] public int? ServiceId { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FromDate > ToDate)
            yield return new("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
    }
}
