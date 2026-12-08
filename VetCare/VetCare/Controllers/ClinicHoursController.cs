
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.ViewModels;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin)]
    public class ClinicHoursController : Controller
    {
        private readonly ApplicationDbContext _context;

        private static readonly DayOfWeek[] Days =
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday,
            DayOfWeek.Sunday
        };

        public ClinicHoursController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var clinic = await _context.Clinics
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            if (clinic == null)
                return RedirectToAction("Index", "Clinic");

            var records = await _context.ClinicWorkingHours
                .Where(h => h.ClinicId == clinic.Id)
                .ToListAsync();

            var model = new ClinicWorkingHoursViewModel();

            foreach (var day in Days)
            {
                var existing = records.FirstOrDefault(
                    h => h.DayOfWeek == day);

                model.Hours.Add(new ClinicWorkingHourInput
                {
                    OpeningTime = existing?.OpeningTime
                        ?? new TimeOnly(9, 0),

                    ClosingTime = existing?.ClosingTime
                        ?? new TimeOnly(18, 0),

                    IsClosed = existing?.IsClosed
                        ?? (day == DayOfWeek.Sunday)
                });
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(
            ClinicWorkingHoursViewModel model)
        {
            var clinic = await _context.Clinics
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            if (clinic == null)
                return RedirectToAction("Index", "Clinic");

            if (model.Hours.Count != Days.Length)
                return BadRequest("Geçersiz çalışma programı.");

            // Sunucu tarafında saat doğrulaması
            for (int i = 0; i < Days.Length; i++)
            {
                var hour = model.Hours[i];

                if (hour.IsClosed)
                    continue;

                if (!hour.OpeningTime.HasValue)
                {
                    ModelState.AddModelError(
                        $"Hours[{i}].OpeningTime",
                        "Açılış saati zorunludur.");
                }

                if (!hour.ClosingTime.HasValue)
                {
                    ModelState.AddModelError(
                        $"Hours[{i}].ClosingTime",
                        "Kapanış saati zorunludur.");
                }

                if (hour.OpeningTime.HasValue &&
                    hour.ClosingTime.HasValue &&
                    hour.OpeningTime.Value >=
                    hour.ClosingTime.Value)
                {
                    ModelState.AddModelError(
                        $"Hours[{i}].ClosingTime",
                        "Kapanış saati açılış saatinden sonra olmalıdır.");
                }
            }

            if (!ModelState.IsValid)
                return View(model);

            var existingHours = await _context.ClinicWorkingHours
                .Where(h => h.ClinicId == clinic.Id)
                .ToListAsync();

            for (int i = 0; i < Days.Length; i++)
            {
                var input = model.Hours[i];
                var day = Days[i];

                var record = existingHours.FirstOrDefault(
                    h => h.DayOfWeek == day);

                if (record == null)
                {
                    record = new ClinicWorkingHour
                    {
                        ClinicId = clinic.Id,
                        DayOfWeek = day
                    };

                    _context.ClinicWorkingHours.Add(record);
                }

                record.IsClosed = input.IsClosed;

                record.OpeningTime = input.OpeningTime
                    ?? new TimeOnly(9, 0);

                record.ClosingTime = input.ClosingTime
                    ?? new TimeOnly(18, 0);
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Çalışma saatleri başarıyla kaydedildi.";

            return RedirectToAction(nameof(Index));
        }
    }
}
