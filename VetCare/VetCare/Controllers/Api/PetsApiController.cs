using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.DTOs;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.Controllers.Api;

[ApiController, Route("api/pets"), Authorize(Policy = ApiAccess.Policy)]
[ProducesResponseType<ProblemDetails>(404)]
[ProducesResponseType<ValidationProblemDetails>(400)]
public class PetsApiController(PetHistoryService history, ExaminationService examinations) : ControllerBase
{
    private IQueryable<Pet> Pets => history.AccessiblePets(User).AsNoTracking();

    private static IQueryable<PetDto> Project(IQueryable<Pet> pets) =>
        pets.Select(p => new PetDto(p.Id, p.Name, p.Species, p.Breed, p.BirthDate, p.Weight, p.Gender));

    [HttpGet, Authorize(Roles = ApiAccess.Owners)]
    [ProducesResponseType<PageDto<PetDto>>(200)]
    public async Task<ActionResult<PageDto<PetDto>>> List([FromQuery] PageQuery page, CancellationToken ct) =>
        await Project(Pets.OrderBy(p => p.Name).ThenBy(p => p.Id)).PageAsync(page, ct);

    [HttpGet("{id:int}"), Authorize(Roles = ApiAccess.Owners)]
    [ProducesResponseType<PetDto>(200)]
    public async Task<ActionResult<PetDto>> Details(int id, CancellationToken ct) =>
        await Project(Pets.Where(p => p.Id == id)).SingleOrDefaultAsync(ct) is { } pet ? pet : NotFound();

    [HttpGet("{id:int}/vaccinations")]
    [ProducesResponseType<PageDto<VaccinationRecordDto>>(200)]
    public async Task<ActionResult<PageDto<VaccinationRecordDto>>> Vaccinations(
        int id, [FromQuery] PageQuery page, CancellationToken ct)
    {
        var records = history.AccessibleVaccinations(User).AsNoTracking().Where(v => v.PetId == id);
        if (!await Pets.AnyAsync(p => p.Id == id, ct) && !await records.AnyAsync(ct))
            return NotFound();
        return await records.OrderByDescending(v => v.VaccinationDate).ThenByDescending(v => v.Id)
            .Select(v => new VaccinationRecordDto(v.VaccineName, v.VaccinationDate, v.NextDoseDate,
                v.Veterinarian.User.FirstName + " " + v.Veterinarian.User.LastName, v.Notes))
            .PageAsync(page, ct);
    }

    [HttpGet("{id:int}/examinations")]
    [ProducesResponseType<PageDto<ExaminationRecordDto>>(200)]
    public async Task<ActionResult<PageDto<ExaminationRecordDto>>> Examinations(
        int id, [FromQuery] PageQuery page, CancellationToken ct)
    {
        var records = examinations.AccessibleRecords(User).Where(e => e.Appointment.PetId == id);
        if (!await Pets.AnyAsync(p => p.Id == id, ct) && !await records.AnyAsync(ct))
            return NotFound();
        return await records.OrderByDescending(e => e.Appointment.StartTime).ThenByDescending(e => e.Id)
            .Select(e => new ExaminationRecordDto(e.AppointmentId, e.Appointment.StartTime,
                e.Appointment.Veterinarian.User.FirstName + " " + e.Appointment.Veterinarian.User.LastName,
                e.Appointment.Service.Name, e.Findings, e.Diagnosis, e.Treatment, e.Recommendations, e.FollowUpDate))
            .PageAsync(page, ct);
    }

    [HttpGet("{id:int}/health-history"), Authorize(Roles = ApiAccess.Owners)]
    [ProducesResponseType<PetHealthHistoryDto>(200)]
    public async Task<ActionResult<PetHealthHistoryDto>> HealthHistory(int id, CancellationToken ct)
    {
        var data = await history.GetAsync(User, id, ct);
        if (data == null) return NotFound();
        return new PetHealthHistoryDto(data.PetId, data.Name, data.Species,
            data.Vaccinations.Select(v => new VaccinationRecordDto(v.Name, v.Date,
                v.NextDoseDate, v.Veterinarian, v.Notes)).ToList(),
            data.Examinations.Select(e => new ExaminationRecordDto(e.AppointmentId, e.StartTime,
                e.VeterinarianName, e.ServiceName, e.Record!.Findings, e.Record.Diagnosis, e.Record.Treatment,
                e.Record.Recommendations, e.Record.FollowUpDate)).ToList(),
            data.Appointments.Select(a => new HistoryAppointmentDto(a.Id, a.StartTime, a.Service,
                a.Veterinarian, a.Status.ToString())).ToList(),
            data.Upcoming.Select(p => new PlannedCareDto(p.Date, p.Description)).ToList());
    }
}
