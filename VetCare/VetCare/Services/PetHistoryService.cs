using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.ViewModels;

namespace VetCare.Services;

public class PetHistoryService(ApplicationDbContext db, AppointmentService appointments,
    ExaminationService examinations)
{
    public static string DoseStatus(DateOnly? nextDose, DateOnly today) => nextDose switch
    {
        null => "Belirtilmedi",
        _ when nextDose < today => "Tarihi Geçmiş",
        _ when nextDose <= today.AddDays(30) => "Yaklaşıyor",
        _ => "Planlandı"
    };

    // MVC düzenleme akışları izlenen sorgu kullanır. Okuyucular AsNoTracking ekler.
    public IQueryable<Pet> AccessiblePets(ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(id))
            return db.Pets.Where(p => false);
        if (user.IsInRole(RoleNames.Admin)) return db.Pets;
        return user.IsInRole(RoleNames.Member) ? db.Pets.Where(p => p.OwnerId == id) : db.Pets.Where(p => false);
    }

    public IQueryable<VaccinationRecord> AccessibleVaccinations(ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(id))
            return db.VaccinationRecords.Where(v => false);
        if (user.IsInRole(RoleNames.Admin)) return db.VaccinationRecords;
        if (user.IsInRole(RoleNames.Veterinarian))
            return db.VaccinationRecords.Where(v => v.Veterinarian.IsActive && v.Veterinarian.UserId == id);
        return user.IsInRole(RoleNames.Member)
            ? db.VaccinationRecords.Where(v => v.Pet.OwnerId == id)
            : db.VaccinationRecords.Where(v => false);
    }

    public async Task<PetHistoryViewModel?> GetAsync(ClaimsPrincipal user, int petId, CancellationToken ct = default)
    {
        var pet = await AccessiblePets(user).AsNoTracking().Where(p => p.Id == petId)
            .Select(p => new { p.Name, p.Species }).SingleOrDefaultAsync(ct);
        if (pet == null)
            return null;

        var vaccinations = await AccessibleVaccinations(user).AsNoTracking()
            .Where(v => v.PetId == petId)
            .OrderByDescending(v => v.VaccinationDate)
            .Select(v => new PetVaccination(v.VaccineName, v.VaccinationDate, v.NextDoseDate,
                v.Veterinarian.User.FirstName + " " + v.Veterinarian.User.LastName, v.Notes))
            .ToListAsync(ct);
        var visits = await examinations.ListAsync(user, petId, ct);
        var bookings = await appointments.AccessibleAppointments(user)
            .Where(a => a.PetId == petId)
            .OrderByDescending(a => a.StartTime)
            .Select(a => new PetAppointment(a.Id, a.StartTime, a.Service.Name,
                a.Veterinarian.User.FirstName + " " + a.Veterinarian.User.LastName, a.Status))
            .ToListAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var upcoming = vaccinations.Where(v => v.NextDoseDate >= today)
            .Select(v => new PlannedCare(v.NextDoseDate!.Value, "Aşı · " + v.Name))
            .Concat(visits.Where(v => v.Record?.FollowUpDate >= today)
                .Select(v => new PlannedCare(v.Record!.FollowUpDate!.Value, "Kontrol muayenesi · " + v.VeterinarianName)))
            .OrderBy(c => c.Date).ToList();

        return new(petId, pet.Name, pet.Species, vaccinations, visits, bookings, upcoming);
    }
}
