using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.DTOs;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.Controllers.Api;

[ApiController, Route("api"), AllowAnonymous]
[ProducesResponseType<ValidationProblemDetails>(400)]
public class CatalogApiController(ApplicationDbContext db, AppointmentService appointments) : ControllerBase
{
    private IQueryable<ClinicDto> Clinics(int? id = null) => db.Clinics.AsNoTracking()
        .Where(c => c.IsActive && (!id.HasValue || c.Id == id))
        .OrderBy(c => c.Id)
        .Select(c => new ClinicDto(c.Id, c.Name, c.Address, c.PhoneNumber, c.Email));

    [HttpGet("clinics")]
    [ProducesResponseType<List<ClinicDto>>(200)]
    public async Task<ActionResult<List<ClinicDto>>> GetClinics(CancellationToken ct) =>
        await Clinics().ToListAsync(ct);

    [HttpGet("clinics/{id:int}"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ClinicDto>(200)]
    public async Task<ActionResult<ClinicDto>> GetClinic(int id, CancellationToken ct) =>
        await Clinics(id).FirstOrDefaultAsync(ct) is { } clinic ? clinic : NotFound();

    [HttpGet("clinics/{id:int}/working-hours"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<List<ClinicWorkingHourDto>>(200)]
    public async Task<ActionResult<List<ClinicWorkingHourDto>>> Hours(int id, CancellationToken ct)
    {
        if (!await Clinics(id).AnyAsync(ct))
            return NotFound();
        return await db.ClinicWorkingHours.AsNoTracking()
            .Where(h => h.ClinicId == id && h.Clinic.IsActive)
            .OrderBy(h => ((int)h.DayOfWeek + 6) % 7)
            .Select(h => new ClinicWorkingHourDto(h.DayOfWeek.ToString(),
                h.IsClosed ? null : h.OpeningTime, h.IsClosed ? null : h.ClosingTime, h.IsClosed))
            .ToListAsync(ct);
    }

    private IQueryable<Service> ActiveServices => db.Services.AsNoTracking()
        .Where(s => s.IsActive && s.Clinic.IsActive);

    private static IQueryable<ServiceDto> ProjectServices(IQueryable<Service> services) =>
        services.OrderBy(s => s.Name).ThenBy(s => s.Id)
            .Select(s => new ServiceDto(s.Id, s.ClinicId, s.Name, s.Description,
                s.DurationMinutes, s.Price, s.IsActive));

    [HttpGet("services")]
    [ProducesResponseType<PageDto<ServiceDto>>(200)]
    public async Task<ActionResult<PageDto<ServiceDto>>> GetServices([FromQuery] ServiceQuery filter, CancellationToken ct)
    {
        var query = ActiveServices;
        if (!string.IsNullOrWhiteSpace(filter.Search))
            query = query.Where(s => s.Name.Contains(filter.Search.Trim()));
        if (filter.IsActive.HasValue) query = query.Where(s => s.IsActive == filter.IsActive);
        if (filter.MinDuration.HasValue) query = query.Where(s => s.DurationMinutes >= filter.MinDuration);
        if (filter.MaxDuration.HasValue) query = query.Where(s => s.DurationMinutes <= filter.MaxDuration);
        if (filter.MinPrice.HasValue) query = query.Where(s => s.Price >= filter.MinPrice);
        if (filter.MaxPrice.HasValue) query = query.Where(s => s.Price <= filter.MaxPrice);
        return await ProjectServices(query).PageAsync(filter, ct);
    }

    [HttpGet("services/{id:int}"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ServiceDto>(200)]
    public async Task<ActionResult<ServiceDto>> GetService(int id, CancellationToken ct) =>
        await ProjectServices(ActiveServices.Where(s => s.Id == id)).FirstOrDefaultAsync(ct)
            is { } service ? service : NotFound();

    private IQueryable<Veterinarian> ActiveVets => db.Veterinarians.AsNoTracking()
        .Where(v => v.IsActive && v.Clinic.IsActive);

    private IQueryable<ServiceDto> VetServices(int id) =>
        ProjectServices(ActiveServices.Where(s => db.VeterinarianServices.Any(link =>
            link.ServiceId == s.Id && link.VeterinarianId == id && link.Veterinarian.IsActive &&
            link.Veterinarian.ClinicId == s.ClinicId)));

    private IQueryable<SpecializationDto> VetSpecializations(int id) =>
        db.VeterinarianSpecializations.AsNoTracking()
            .Where(x => x.VeterinarianId == id && x.Veterinarian.IsActive && x.Veterinarian.Clinic.IsActive)
            .OrderBy(x => x.Specialization.Name).ThenBy(x => x.SpecializationId)
            .Select(x => new SpecializationDto(x.SpecializationId, x.Specialization.Name,
                x.Specialization.Description));

    [HttpGet("veterinarians")]
    [ProducesResponseType<PageDto<VeterinarianDto>>(200)]
    public async Task<ActionResult<PageDto<VeterinarianDto>>> GetVeterinarians(
        [FromQuery] VeterinarianQuery filter, CancellationToken ct)
    {
        var query = ActiveVets;
        if (!string.IsNullOrWhiteSpace(filter.Search))
            query = query.Where(v => (v.User.FirstName + " " + v.User.LastName).Contains(filter.Search.Trim()));
        if (filter.ServiceId.HasValue)
            query = query.Where(v => db.VeterinarianServices.Any(s =>
                s.VeterinarianId == v.Id && s.ServiceId == filter.ServiceId &&
                s.Service.IsActive && s.Service.ClinicId == v.ClinicId));
        if (filter.SpecializationId.HasValue)
            query = query.Where(v => db.VeterinarianSpecializations.Any(s =>
                s.VeterinarianId == v.Id && s.SpecializationId == filter.SpecializationId));
        if (filter.Date is { } date)
        {
            var ids = await appointments.GetBookableVeterinarianIdsAsync(query, filter.ServiceId, date, ct);
            query = query.Where(v => ids.Contains(v.Id));
        }

        return await query.OrderBy(v => v.User.FirstName).ThenBy(v => v.User.LastName).ThenBy(v => v.Id)
            .Select(v => new VeterinarianDto(v.Id, v.ClinicId, v.User.FirstName + " " + v.User.LastName, v.Title))
            .PageAsync(filter, ct);
    }

    [HttpGet("veterinarians/{id:int}"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<VeterinarianDetailDto>(200)]
    public async Task<ActionResult<VeterinarianDetailDto>> VeterinarianDetails(int id, CancellationToken ct)
    {
        var vet = await ActiveVets.Where(v => v.Id == id)
            .Select(v => new { v.Id, v.ClinicId, Name = v.User.FirstName + " " + v.User.LastName, v.Title, v.Biography })
            .SingleOrDefaultAsync(ct);
        if (vet == null) return NotFound();
        return new VeterinarianDetailDto(vet.Id, vet.ClinicId, vet.Name, vet.Title, vet.Biography,
            await VetSpecializations(id).ToListAsync(ct), await VetServices(id).ToListAsync(ct));
    }

    [HttpGet("veterinarians/{id:int}/services"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<List<ServiceDto>>(200)]
    public async Task<ActionResult<List<ServiceDto>>> GetVetServices(int id, CancellationToken ct) =>
        await ActiveVets.AnyAsync(v => v.Id == id, ct) ? await VetServices(id).ToListAsync(ct) : NotFound();

    [HttpGet("veterinarians/{id:int}/specializations"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<List<SpecializationDto>>(200)]
    public async Task<ActionResult<List<SpecializationDto>>> GetSpecializations(int id, CancellationToken ct) =>
        await ActiveVets.AnyAsync(v => v.Id == id, ct) ? await VetSpecializations(id).ToListAsync(ct) : NotFound();

    [HttpGet("veterinarians/{id:int}/availability"), ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<PageDto<VeterinarianAvailabilityDto>>(200)]
    public async Task<ActionResult<PageDto<VeterinarianAvailabilityDto>>> Availability(int id,
        [FromQuery] CalendarQuery filter, CancellationToken ct)
    {
        if (!await ActiveVets.AnyAsync(v => v.Id == id, ct)) return NotFound();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = filter.Date ?? today;
        var to = filter.Date ?? today.AddDays(90);
        return await db.VeterinarianAvailabilities.AsNoTracking()
            .Where(a => a.VeterinarianId == id && a.Veterinarian.IsActive && a.Veterinarian.Clinic.IsActive &&
                a.IsAvailable && a.Date >= from && a.Date <= to)
            .OrderBy(a => a.Date).ThenBy(a => a.StartTime).ThenBy(a => a.Id)
            .Select(a => new VeterinarianAvailabilityDto(a.Date, a.StartTime, a.EndTime))
            .PageAsync(filter, ct);
    }
}
