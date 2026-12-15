using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.ViewModels;

namespace VetCare.Services;

public record ExaminationResult(bool Success, string? Error = null, bool Conflict = false);

public class ExaminationService(ApplicationDbContext db, AppointmentService appointments)
{
    public static bool CanWrite(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true &&
        (user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Veterinarian));

    private IQueryable<Appointment> Completed(ClaimsPrincipal user) =>
        appointments.AccessibleAppointments(user)
            .Where(a => a.Status == AppointmentStatus.Completed);

    // Tekil kayıt anahtarı her zaman randevu numarasıdır.
    public Task<ExaminationVisit?> GetVisitAsync(ClaimsPrincipal user, int appointmentId) =>
        Project(Completed(user).Where(a => a.Id == appointmentId)).SingleOrDefaultAsync();

    public IQueryable<ExaminationRecord> AccessibleRecords(ClaimsPrincipal user)
    {
        var visits = Completed(user);
        return db.ExaminationRecords.AsNoTracking()
            .Where(e => visits.Any(a => a.Id == e.AppointmentId));
    }

    public Task<List<ExaminationVisit>> ListAsync(ClaimsPrincipal user, int? petId = null,
        CancellationToken ct = default)
    {
        var query = Completed(user)
            .Where(a => db.ExaminationRecords.Any(e => e.AppointmentId == a.Id));
        if (petId.HasValue)
            query = query.Where(a => a.PetId == petId.Value);

        return Project(query.OrderByDescending(a => a.StartTime)).ToListAsync(ct);
    }

    private IQueryable<ExaminationVisit> Project(IQueryable<Appointment> query) =>
        query.Select(a => new ExaminationVisit(
            a.Id, a.PetId, a.Pet.Name, a.Pet.Owner.FirstName + " " + a.Pet.Owner.LastName,
            a.Veterinarian.User.FirstName + " " + a.Veterinarian.User.LastName,
            a.Service.Name, a.StartTime,
            db.ExaminationRecords.FirstOrDefault(e => e.AppointmentId == a.Id)));

    public async Task<ExaminationResult> SaveAsync(ClaimsPrincipal user, int appointmentId,
        ExaminationFormViewModel input, bool edit)
    {
        if (!CanWrite(user))
            return new(false, "Muayene kaydı yazma yetkiniz yok.");

        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), errors, true))
            return new(false, errors[0].ErrorMessage);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var visit = await Completed(user).Where(a => a.Id == appointmentId)
            .Select(a => new { a.StartTime }).SingleOrDefaultAsync();
        if (visit == null)
            return new(false, "Tamamlanmış ve erişilebilir bir randevu bulunamadı.");

        var record = edit
            ? await db.ExaminationRecords.SingleOrDefaultAsync(e => e.AppointmentId == appointmentId)
            : new ExaminationRecord { AppointmentId = appointmentId, CreatedAt = DateTime.UtcNow };
        if (record == null)
            return new(false, "Düzenlenecek muayene kaydı bulunamadı.");

        if (input.FollowUpDate is { } date && date != record.FollowUpDate &&
            (date <= DateOnly.FromDateTime(visit.StartTime) || date < DateOnly.FromDateTime(DateTime.Today)))
            return new(false, "Kontrol tarihi muayene gününden sonra olmalı ve geçmişte olmamalıdır.");

        record.Findings = input.Findings.Trim();
        record.Diagnosis = input.Diagnosis?.Trim();
        record.Treatment = input.Treatment?.Trim();
        record.Recommendations = input.Recommendations?.Trim();
        record.FollowUpDate = input.FollowUpDate;

        if (edit)
            record.UpdatedAt = DateTime.UtcNow;
        else
            db.ExaminationRecords.Add(record);

        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new(true);
        }
        catch (DbUpdateException ex) when (!edit &&
            ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            // Eşzamanlı iki istekte son kararı benzersiz AppointmentId indeksi verir.
            db.Entry(record).State = EntityState.Detached;
            return new(false, "Bu randevunun muayene kaydı zaten var.", Conflict: true);
        }
    }
}
