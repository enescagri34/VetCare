using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.ViewModels;

namespace VetCare.Services;

public class DashboardService(ApplicationDbContext db, AppointmentService appointments,
    PetHistoryService history, ExaminationService exams)
{
    private IQueryable<VisitRow> Visits(ClaimsPrincipal user) =>
        appointments.AccessibleAppointments(user).Select(a => new VisitRow
        {
            Id = a.Id, Pet = a.Pet.Name, Service = a.Service.Name, Start = a.StartTime, Status = a.Status,
            Examined = db.ExaminationRecords.Any(e => e.AppointmentId == a.Id),
            LastChange = a.UpdatedAt ?? a.CreatedAt
        });

    private static Task<List<VisitRow>> Next(IQueryable<VisitRow> rows, CancellationToken ct) =>
        rows.Where(a => a.Status == AppointmentStatus.Approved && a.Start >= DateTime.Now)
            .OrderBy(a => a.Start).Take(8).ToListAsync(ct);

    private static Task<List<VisitRow>> Waiting(IQueryable<VisitRow> rows, CancellationToken ct) =>
        rows.Where(a => a.Status == AppointmentStatus.Pending).OrderBy(a => a.Start).Take(8).ToListAsync(ct);

    public async Task<AdminOverview> AdminAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var rows = Visits(user);
        var scoped = appointments.AccessibleAppointments(user);
        var counts = await scoped.GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var popular = await scoped.GroupBy(a => a.Service.Name)
            .Select(g => new { g.Key, Count = g.Count() }).OrderByDescending(g => g.Count)
            .Take(6).Select(g => new ServiceCount(g.Key, g.Count)).ToListAsync(ct);
        return new(await db.Users.CountAsync(ct), await db.Veterinarians.CountAsync(ct),
            await db.Pets.CountAsync(ct), await db.Services.CountAsync(ct), await db.VaccinationRecords.CountAsync(ct),
            await db.ExaminationRecords.CountAsync(ct),
            await scoped.Where(a => a.Status == AppointmentStatus.Completed).SumAsync(a => a.Price, ct),
            counts, await Next(rows, ct), await Waiting(rows, ct),
            await rows.OrderByDescending(a => a.LastChange).Take(5).ToListAsync(ct), popular);
    }

    public async Task<DashboardViewModel?> PersonalAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var uid = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var vet = user.IsInRole(RoleNames.Veterinarian);
        var day = DateTime.Today;
        var today = DateOnly.FromDateTime(day);
        var name = await db.Users.Where(u => u.Id == uid).Select(u => u.FirstName).SingleOrDefaultAsync(ct);
        if (name == null) return null;
        var doctors = db.Veterinarians.Where(v => v.UserId == uid && v.IsActive);
        if (vet && !await doctors.AnyAsync(ct)) return null;

        var rows = Visits(user);
        var doses = history.AccessibleVaccinations(user).AsNoTracking();
        doses = vet ? doses.OrderByDescending(v => v.VaccinationDate)
            : doses.Where(v => v.NextDoseDate != null).OrderBy(v => v.NextDoseDate);
        return new(name, vet,
            vet ? [] : await history.AccessiblePets(user).AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct),
            vet ? await rows.Where(a => a.Start >= day && a.Start < day.AddDays(1)).OrderBy(a => a.Start).ToListAsync(ct) : [],
            await Next(rows, ct), await Waiting(rows, ct),
            vet ? await rows.Where(a => a.Status == AppointmentStatus.Completed)
                .OrderByDescending(a => a.Start).Take(8).ToListAsync(ct) : [],
            vet ? await db.VeterinarianAvailabilities.AsNoTracking()
                .Where(w => doctors.Any(v => v.Id == w.VeterinarianId) && w.Date >= today && w.IsAvailable)
                .OrderBy(w => w.Date).ThenBy(w => w.StartTime).Take(8)
                .Select(w => new WorkWindow(w.Date, w.StartTime, w.EndTime)).ToListAsync(ct) : [],
            await doses.Select(v => new CareRow(v.PetId, v.Pet.Name, v.VaccineName,
                vet ? v.VaccinationDate : v.NextDoseDate)).ToListAsync(ct),
            vet ? [] : await exams.AccessibleRecords(user).Where(e => e.FollowUpDate >= today)
                .OrderBy(e => e.FollowUpDate).Select(e => new CareRow(e.Appointment.PetId,
                    e.Appointment.Pet.Name, e.Appointment.Service.Name, e.FollowUpDate)).ToListAsync(ct));
    }
}
