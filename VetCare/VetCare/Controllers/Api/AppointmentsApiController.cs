using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using VetCare.DTOs;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.Controllers.Api;

[ApiController, Route("api/appointments"), Authorize(Policy = ApiAccess.Policy)]
[ProducesResponseType<ProblemDetails>(404)]
[ProducesResponseType<ValidationProblemDetails>(400)]
public class AppointmentsApiController(AppointmentService appointments) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageDto<AppointmentDto>>(200)]
    public async Task<ActionResult<PageDto<AppointmentDto>>> List(
        [FromQuery] AppointmentQuery filter, CancellationToken ct)
    {
        var query = appointments.AccessibleAppointments(User);
        if (filter.Status.HasValue) query = query.Where(a => a.Status == filter.Status);
        if (filter.VeterinarianId.HasValue) query = query.Where(a => a.VeterinarianId == filter.VeterinarianId);
        if (filter.PetId.HasValue) query = query.Where(a => a.PetId == filter.PetId);
        if (filter.ServiceId.HasValue) query = query.Where(a => a.ServiceId == filter.ServiceId);
        if (filter.FromDate is { } from)
        {
            var start = from.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.StartTime >= start);
        }
        if (filter.ToDate is { } to)
        {
            var end = to.ToDateTime(TimeOnly.MaxValue);
            query = query.Where(a => a.StartTime <= end);
        }

        return await query.OrderByDescending(a => a.StartTime).ThenByDescending(a => a.Id)
            .Select(a => new AppointmentDto(a.Id, a.PetId, a.VeterinarianId, a.ServiceId, a.StartTime,
                a.EndTime, a.DurationMinutes, a.Price, a.Status.ToString())).PageAsync(filter, ct);
    }

    private Task<AppointmentDetailDto?> FindAsync(int id, CancellationToken ct) =>
        appointments.AccessibleAppointments(User).Where(a => a.Id == id)
            .Select(a => new AppointmentDetailDto(a.Id, a.PetId, a.VeterinarianId, a.ServiceId, a.StartTime,
                a.EndTime, a.DurationMinutes, a.Price, a.Status.ToString(), a.OwnerNotes, a.RejectionReason,
                DateTime.SpecifyKind(a.CreatedAt, DateTimeKind.Utc),
                a.UpdatedAt.HasValue ? DateTime.SpecifyKind(a.UpdatedAt.Value, DateTimeKind.Utc) : null))
            .SingleOrDefaultAsync(ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<AppointmentDetailDto>(200)]
    public async Task<ActionResult<AppointmentDetailDto>> Details(int id, CancellationToken ct) =>
        await FindAsync(id, ct) is { } dto ? dto : NotFound();

    [HttpGet("available-slots"), Authorize(Roles = ApiAccess.Owners)]
    [ProducesResponseType<List<AvailableSlotDto>>(200)]
    public async Task<ActionResult<List<AvailableSlotDto>>> Slots(
        [FromQuery, Range(1, int.MaxValue)] int serviceId,
        [FromQuery, Range(1, int.MaxValue)] int veterinarianId,
        [FromQuery, Required] DateOnly? date, CancellationToken ct)
    {
        if (date == null || !AppointmentService.IsBookingDate(date.Value))
            return InvalidField("date", "Tarih bugün ile 90 gün sonrası arasında olmalıdır.");
        var slots = await appointments.GetAvailableSlotsAsync(serviceId, veterinarianId, date.Value, ct);
        return slots.Select(s => new AvailableSlotDto(s.StartTime, s.EndTime)).ToList();
    }

    [HttpPost, Authorize(Roles = ApiAccess.Owners)]
    [ProducesResponseType<AppointmentDetailDto>(201), ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<AppointmentDetailDto>> Create(CreateAppointmentRequestDto input, CancellationToken ct)
    {
        if (!input.TryGetLocalTime(out var start) || start <= DateTime.Now ||
            !AppointmentService.IsBookingDate(DateOnly.FromDateTime(start)))
            return InvalidField("startTime", "Önümüzdeki 90 gün içinde klinik yerel saati kullanınız.");

        var result = await appointments.CreateAsync(User, input.PetId, input.VeterinarianId,
            input.ServiceId, start, input.OwnerNotes, ct);
        if (!result.Success) return Failure(result);
        var id = result.AppointmentId!.Value;
        return CreatedAtAction(nameof(Details), new { id }, result.Created);
    }

    [HttpPost("{id:int}/approve"), Authorize(Roles = ApiAccess.Staff)]
    [ProducesResponseType(204), ProducesResponseType<ProblemDetails>(409)]
    public Task<IActionResult> Approve(int id, CancellationToken ct) =>
        ChangeAsync(id, AppointmentStatus.Pending, AppointmentStatus.Approved, ct);

    [HttpPost("{id:int}/reject"), Authorize(Roles = ApiAccess.Staff)]
    [ProducesResponseType(204), ProducesResponseType<ProblemDetails>(409)]
    public Task<IActionResult> Reject(int id, RejectAppointmentRequestDto input, CancellationToken ct) =>
        ChangeAsync(id, AppointmentStatus.Pending, AppointmentStatus.Rejected, ct, input.RejectionReason);

    [HttpPost("{id:int}/complete"), Authorize(Roles = ApiAccess.Staff)]
    [ProducesResponseType(204), ProducesResponseType<ProblemDetails>(409)]
    public Task<IActionResult> Complete(int id, CancellationToken ct) =>
        ChangeAsync(id, AppointmentStatus.Approved, AppointmentStatus.Completed, ct);

    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(204), ProducesResponseType<ProblemDetails>(409)]
    public async Task<IActionResult> Cancel(int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelAppointmentRequestDto? input,
        CancellationToken ct)
    {
        var expected = input != null ? Enum.Parse<AppointmentStatus>(input.ExpectedStatus) :
            await appointments.AccessibleAppointments(User).Where(a => a.Id == id)
                .Select(a => (AppointmentStatus?)a.Status).SingleOrDefaultAsync(ct);
        if (!expected.HasValue) return NotFound();
        return await ChangeAsync(id, expected.Value, AppointmentStatus.Cancelled, ct);
    }

    private async Task<IActionResult> ChangeAsync(int id, AppointmentStatus expected, AppointmentStatus target,
        CancellationToken ct, string? reason = null)
    {
        var result = await appointments.ChangeStatusAsync(User, id, expected, target, reason, ct);
        return result.Success ? NoContent() : Failure(result);
    }

    private ActionResult InvalidField(string key, string message)
    {
        ModelState.AddModelError(key, message);
        return ValidationProblem(ModelState);
    }

    private ObjectResult Failure(AppointmentResult result)
    {
        var status = result.Code switch
        {
            AppointmentError.InvalidInput => 400,
            AppointmentError.Forbidden => 403,
            AppointmentError.NotFound => 404,
            AppointmentError.SlotUnavailable or AppointmentError.InvalidTransition
                or AppointmentError.ConcurrentChange => 409,
            _ => 500
        };
        return Problem(statusCode: status, title: result.Error,
            extensions: new Dictionary<string, object?> { ["code"] = result.Code.ToString() });
    }
}
