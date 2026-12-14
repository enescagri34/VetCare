using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.ViewModels;

namespace VetCare.Services;

public class PetHistoryService(ApplicationDbContext db, AppointmentService appointments,
    ExaminationService examinations)
{
    public async Task<PetHistoryViewModel?> GetAsync(ClaimsPrincipal user, int petId)
    {
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var admin = user.IsInRole(RoleNames.Admin);
        if (user.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(userId) ||
            (!admin && !user.IsInRole(RoleNames.Member)))
            return null;

        var pet = await db.Pets.AsNoTracking()
            .Where(p => p.Id == petId && (admin || p.OwnerId == userId))
            .Select(p => new { p.Name, p.Species }).SingleOrDefaultAsync();
        if (pet == null)
            return null;

        var vaccinations = await db.VaccinationRecords.AsNoTracking()
            .Where(v => v.PetId == petId && (admin || v.Pet.OwnerId == userId))
            .OrderByDescending(v => v.VaccinationDate)
            .Select(v => new PetVaccination(v.VaccineName, v.VaccinationDate, v.NextDoseDate,
                v.Veterinarian.User.FirstName + " " + v.Veterinarian.User.LastName, v.Notes))
            .ToListAsync();
        var visits = await examinations.ListAsync(user, petId);
        var bookings = await appointments.AccessibleAppointments(user)
            .Where(a => a.PetId == petId)
            .OrderByDescending(a => a.StartTime)
            .Select(a => new PetAppointment(a.Id, a.StartTime, a.Service.Name,
                a.Veterinarian.User.FirstName + " " + a.Veterinarian.User.LastName, a.Status))
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var upcoming = vaccinations.Where(v => v.NextDoseDate >= today)
            .Select(v => new PlannedCare(v.NextDoseDate!.Value, "Aşı · " + v.Name))
            .Concat(visits.Where(v => v.Record?.FollowUpDate >= today)
                .Select(v => new PlannedCare(v.Record!.FollowUpDate!.Value, "Kontrol muayenesi · " + v.VeterinarianName)))
            .OrderBy(c => c.Date).ToList();

        return new(petId, pet.Name, pet.Species, vaccinations, visits, bookings, upcoming);
    }
}
