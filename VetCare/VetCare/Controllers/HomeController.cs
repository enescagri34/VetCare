using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.ViewModels;

namespace VetCare.Controllers;

public class HomeController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var clinic = await db.Clinics.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Id).FirstOrDefaultAsync(ct);
        if (clinic == null) return View(new HomeViewModel(null, [], [], []));
        var services = await db.Services.AsNoTracking().Where(s => s.IsActive && s.ClinicId == clinic.Id)
            .OrderBy(s => s.Name).ToListAsync(ct);
        var doctors = await db.Veterinarians.AsNoTracking().Where(v => v.IsActive && v.ClinicId == clinic.Id)
            .OrderBy(v => v.User.FirstName).Select(v => new DoctorCard(v.User.FirstName + " " + v.User.LastName,
                v.Title, db.VeterinarianSpecializations.Where(x => x.VeterinarianId == v.Id)
                    .OrderBy(x => x.Specialization.Name).Select(x => x.Specialization.Name).ToList())).ToListAsync(ct);
        var hours = await db.ClinicWorkingHours.AsNoTracking().Where(h => h.ClinicId == clinic.Id)
            .OrderBy(h => ((int)h.DayOfWeek + 6) % 7).ToListAsync(ct);
        return View(new HomeViewModel(clinic, services, doctors, hours));
    }

    public IActionResult Privacy() => View();

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error(int code = 500)
    {
        Response.StatusCode = code is >= 400 and <= 599 ? code : 500;
        return View(Response.StatusCode);
    }
}
