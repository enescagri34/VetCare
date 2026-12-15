using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using VetCare.DTOs;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.Mcp.Tools;

[McpServerToolType]
public sealed class ClinicTools(AppointmentService appointments, PetHistoryService history)
{
    private static CallToolResult Result<T>(T value, bool error = false)
    {
        var json = JsonSerializer.SerializeToElement(value, JsonSerializerOptions.Web);
        return new CallToolResult
        {
            IsError = error, StructuredContent = json,
            Content = [new TextContentBlock { Text = json.GetRawText() }]
        };
    }

    private static CallToolResult Error(string code, string message) =>
        Result(new { success = false, code, message }, true);

    [Authorize(Roles = ApiAccess.Owners)]
    [McpServerTool(Name = "get_available_appointment_slots", ReadOnly = true, OpenWorld = false)]
    [Description("Klinik yerel saatinde uygun başlangıç ve bitişleri getirir. Sorgu rezervasyon garantisi vermez.")]
    public async Task<CallToolResult> Slots(
        [Range(1, int.MaxValue)] int serviceId, [Range(1, int.MaxValue)] int veterinarianId,
        [Description("YYYY-MM-DD, bugün ile 90 gün sonrası arasında")] string date, CancellationToken ct)
    {
        if (serviceId <= 0 || veterinarianId <= 0 ||
            !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var day) || !AppointmentService.IsBookingDate(day))
            return Error("InvalidInput", "Hizmet, veteriner veya tarih geçersiz.");

        var info = await appointments.GetBookingInfoAsync(serviceId, veterinarianId, ct);
        var slots = info == null ? [] :
            await appointments.GetAvailableSlotsAsync(serviceId, veterinarianId, day, ct);
        return Result(new
        {
            serviceId, serviceName = info?.ServiceName, veterinarianId,
            veterinarianName = info?.VeterinarianName, date,
            durationMinutes = info?.DurationMinutes, price = info?.Price,
            availableSlots = slots.Select(s => new AvailableSlotDto(s.StartTime, s.EndTime))
        });
    }

    [Authorize(Roles = ApiAccess.Owners + "," + RoleNames.Veterinarian)]
    [McpServerTool(Name = "get_pet_vaccination_schedule", ReadOnly = true, OpenWorld = false)]
    [Description("Yetkili aşı kayıtlarını ve kayıt bazında sonraki doz tarihlerini getirir. Tıbbi öneri içermez.")]
    public async Task<CallToolResult> Vaccinations([Range(1, int.MaxValue)] int petId,
        RequestContext<CallToolRequestParams> context, CancellationToken ct)
    {
        if (petId <= 0) return Error("InvalidInput", "Hayvan numarası geçersiz.");
        var user = context.User!;
        var records = history.AccessibleVaccinations(user).AsNoTracking().Where(v => v.PetId == petId);
        var pet = await history.AccessiblePets(user).AsNoTracking().Where(p => p.Id == petId)
            .Select(p => new { p.Name, p.Species }).SingleOrDefaultAsync(ct)
            ?? await records.Select(v => new { v.Pet.Name, v.Pet.Species }).FirstOrDefaultAsync(ct);
        if (pet == null) return Error("NotFound", "Kayıt bulunamadı.");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var rows = await records.OrderByDescending(v => v.VaccinationDate).ThenByDescending(v => v.Id)
            .Select(v => new { v.VaccineName, v.VaccinationDate, v.NextDoseDate }).ToListAsync(ct);
        var doses = rows.Select(v => new
        {
            v.VaccineName, v.VaccinationDate, v.NextDoseDate,
            status = PetHistoryService.DoseStatus(v.NextDoseDate, today)
        }).ToList();

        return Result(new
        {
            petId, petName = pet.Name, pet.Species, vaccinationHistory = doses,
            upcomingVaccinations = doses.Where(v => v.NextDoseDate >= today).OrderBy(v => v.NextDoseDate),
            overdueVaccinations = doses.Where(v => v.NextDoseDate < today).OrderBy(v => v.NextDoseDate)
        });
    }

    [Authorize(Roles = ApiAccess.Owners)]
    [McpServerTool(Name = "create_appointment", ReadOnly = false, Destructive = false,
        Idempotent = false, OpenWorld = false)]
    [Description("Gerçek bir randevu talebi oluşturur. Kullanıcı seçilen hayvanı, hizmeti, hekimi ve saati onayladıktan sonra çağırın.")]
    public async Task<CallToolResult> Create(
        [Range(1, int.MaxValue)] int petId, [Range(1, int.MaxValue)] int veterinarianId,
        [Range(1, int.MaxValue)] int serviceId,
        [Description("Klinik yerel saati, YYYY-MM-DDTHH:mm:ss, ofsetsiz")] string startTime,
        RequestContext<CallToolRequestParams> context, CancellationToken ct,
        [MaxLength(500)] string ownerNotes = "")
    {
        var input = new CreateAppointmentRequestDto
        {
            PetId = petId, VeterinarianId = veterinarianId, ServiceId = serviceId,
            StartTime = startTime, OwnerNotes = ownerNotes
        };
        if (!Validator.TryValidateObject(input, new ValidationContext(input), null, true) ||
            !input.TryGetLocalTime(out var start) || start <= DateTime.Now ||
            !AppointmentService.IsBookingDate(DateOnly.FromDateTime(start)))
            return Error("InvalidInput", "Randevu bilgileri veya yerel başlangıç saati geçersiz.");

        var user = context.User!;
        var result = await appointments.CreateAsync(user, petId, veterinarianId, serviceId, start,
            string.IsNullOrWhiteSpace(ownerNotes) ? null : ownerNotes, ct);
        if (!result.Success)
            return Error(result.Code.ToString(), result.Error ?? "Randevu oluşturulamadı.");

        var saved = result.Created!;
        return Result(new
        {
            success = true, appointmentId = saved.Id, petId, veterinarianId, serviceId,
            saved.StartTime, saved.EndTime, saved.DurationMinutes, saved.Price,
            saved.Status, message = "Randevu talebi oluşturuldu."
        });
    }
}
