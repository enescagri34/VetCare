
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.Services;
using VetCare.ViewModels;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin + "," +
                       RoleNames.Veterinarian)]
    public class AvailabilityController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AvailabilityController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private bool IsAdmin =>
            User.IsInRole(RoleNames.Admin);

        // Erişilebilen veterinerler
        private IQueryable<Veterinarian> AccessibleVeterinarians()
        {
            var query = _context.Veterinarians.AsQueryable();

            if (!IsAdmin)
            {
                var userId = _userManager.GetUserId(User);

                query = query.Where(v =>
                    v.UserId == userId && v.IsActive);
            }

            return query;
        }

        // Erişilebilen müsaitlik kayıtları
        private IQueryable<VeterinarianAvailability>
            AccessibleRecords()
        {
            return _context.VeterinarianAvailabilities
                .Where(a => AccessibleVeterinarians()
                    .Any(v => v.Id == a.VeterinarianId));
        }

        // READ - Müsaitlikleri listele
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!IsAdmin &&
                !await AccessibleVeterinarians().AnyAsync())
            {
                return Forbid();
            }

            var records = await AccessibleRecords()
                .AsNoTracking()
                .Include(a => a.Veterinarian)
                .ThenInclude(v => v.User)
                .OrderBy(a => a.Date)
                .ThenBy(a => a.StartTime)
                .ToListAsync();

            return View(records);
        }

        // CREATE - Formu göster
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (!IsAdmin &&
                !await AccessibleVeterinarians().AnyAsync())
            {
                return Forbid();
            }

            var model = new AvailabilityFormViewModel();

            await PopulateVeterinariansAsync(model);

            return View("Form", model);
        }

        // CREATE - Müsaitlik kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            AvailabilityFormViewModel model)
        {
            model.Id = 0;

            await ValidateAvailabilityAsync(model);

            if (!ModelState.IsValid)
            {
                await PopulateVeterinariansAsync(model);
                return View("Form", model);
            }

            var record = new VeterinarianAvailability
            {
                VeterinarianId = model.VeterinarianId,
                Date = model.Date!.Value,
                StartTime = model.StartTime!.Value,
                EndTime = model.EndTime!.Value,
                IsAvailable = model.IsAvailable
            };

            _context.VeterinarianAvailabilities.Add(record);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Müsaitlik kaydı başarıyla oluşturuldu.";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE - Düzenleme formu
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var record = await AccessibleRecords()
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (record == null)
                return NotFound();

            if (record.Date <
                DateOnly.FromDateTime(DateTime.Today))
            {
                TempData["ErrorMessage"] =
                    "Geçmiş müsaitlik kayıtları düzenlenemez.";

                return RedirectToAction(nameof(Index));
            }

            var model = new AvailabilityFormViewModel
            {
                Id = record.Id,
                VeterinarianId = record.VeterinarianId,
                Date = record.Date,
                StartTime = record.StartTime,
                EndTime = record.EndTime,
                IsAvailable = record.IsAvailable
            };

            await PopulateVeterinariansAsync(model);

            return View("Form", model);
        }

        // UPDATE - Müsaitliği güncelle
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, AvailabilityFormViewModel model)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            var record = await AccessibleRecords()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (record == null)
                return NotFound();

            if (record.Date <
                DateOnly.FromDateTime(DateTime.Today))
            {
                return BadRequest("Geçmiş kayıt düzenlenemez.");
            }

            model.Id = id;
            model.VeterinarianId = record.VeterinarianId;

            ModelState.Remove(nameof(model.VeterinarianId));

            await ValidateAvailabilityAsync(model);

            if (ModelState.IsValid &&
                await HasAffectedAppointmentsAsync(record, model))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Bu değişiklik mevcut randevuları etkiliyor.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateVeterinariansAsync(model);
                return View("Form", model);
            }

            record.Date = model.Date!.Value;
            record.StartTime = model.StartTime!.Value;
            record.EndTime = model.EndTime!.Value;
            record.IsAvailable = model.IsAvailable;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Müsaitlik kaydı başarıyla güncellendi.";

            return RedirectToAction(nameof(Index));
        }

        // DELETE - Müsaitlik kaydını sil
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            var record = await AccessibleRecords()
                .FirstOrDefaultAsync(a => a.Id == id);

            if (record == null)
                return NotFound();

            if (record.Date <
                DateOnly.FromDateTime(DateTime.Today))
            {
                return BadRequest("Geçmiş kayıt silinemez.");
            }

            if (await HasAffectedAppointmentsAsync(record))
            {
                TempData["ErrorMessage"] =
                    "Bu saat aralığında aktif randevular bulunduğu " +
                    "için kayıt silinemez.";

                return RedirectToAction(nameof(Index));
            }

            _context.VeterinarianAvailabilities.Remove(record);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Müsaitlik kaydı başarıyla silindi.";

            return RedirectToAction(nameof(Index));
        }

        // Veteriner listesini hazırla
        private async Task PopulateVeterinariansAsync(
            AvailabilityFormViewModel model)
        {
            model.Veterinarians =
                await AccessibleVeterinarians()
                    .Where(v => v.IsActive ||
                        (model.Id != 0 &&
                         v.Id == model.VeterinarianId))
                    .AsNoTracking()
                    .OrderBy(v => v.User.FirstName)
                    .Select(v => new SelectListItem
                    {
                        Value = v.Id.ToString(),
                        Text = v.User.FirstName + " " +
                               v.User.LastName
                    })
                    .ToListAsync();

            if (!IsAdmin &&
                model.Veterinarians.Count == 1)
            {
                model.VeterinarianId =
                    int.Parse(model.Veterinarians[0].Value!);
            }
        }

        // Müsaitlik kurallarını doğrula
        private async Task ValidateAvailabilityAsync(
            AvailabilityFormViewModel model)
        {
            var veterinarian =
                await AccessibleVeterinarians()
                    .FirstOrDefaultAsync(v =>
                        v.Id == model.VeterinarianId);

            if (veterinarian == null ||
                (!veterinarian.IsActive &&
                 (model.IsAvailable || model.Id == 0)))
            {
                ModelState.AddModelError(
                    nameof(model.VeterinarianId),
                    "Geçerli bir veteriner seçiniz.");
            }

            if (!ModelState.IsValid)
                return;

            var date = model.Date!.Value;
            var start = model.StartTime!.Value;
            var end = model.EndTime!.Value;

            if (date <
                DateOnly.FromDateTime(DateTime.Today))
            {
                ModelState.AddModelError(
                    nameof(model.Date),
                    "Geçmiş tarihe müsaitlik oluşturulamaz.");
            }

            if (start >= end)
            {
                ModelState.AddModelError(
                    nameof(model.EndTime),
                    "Bitiş saati başlangıçtan sonra olmalıdır.");
            }

            if (!ModelState.IsValid || !model.IsAvailable)
                return;

            var day = date.DayOfWeek;

            // Klinik açık mı?
            bool clinicActive =
                await _context.Clinics.AnyAsync(c =>
                    c.Id == veterinarian!.ClinicId &&
                    c.IsActive);

            var clinicHours = await _context.ClinicWorkingHours
                .FirstOrDefaultAsync(h =>
                    h.ClinicId == veterinarian!.ClinicId &&
                    h.DayOfWeek == day);

            if (!clinicActive ||
                clinicHours == null ||
                clinicHours.IsClosed)
            {
                ModelState.AddModelError(
                    nameof(model.Date),
                    "Klinik bu tarihte hizmet vermemektedir.");

                return;
            }

            // Klinik çalışma saatleri kontrolü
            if (start < clinicHours.OpeningTime ||
                end > clinicHours.ClosingTime)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Müsaitlik klinik çalışma saatleri " +
                    "içerisinde olmalıdır.");
            }

            // Aynı veterinerde saat çakışması kontrolü
            bool overlap =
                await _context.VeterinarianAvailabilities
                    .AnyAsync(a =>
                        a.Id != model.Id &&
                        a.VeterinarianId == model.VeterinarianId &&
                        a.Date == date &&
                        a.IsAvailable &&
                        a.StartTime < end &&
                        a.EndTime > start);

            if (overlap)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Bu saat aralığı mevcut müsaitlik " +
                    "kayıtlarından biriyle çakışmaktadır.");
            }
        }

        // Mevcut randevuları koru
        private async Task<bool> HasAffectedAppointmentsAsync(
            VeterinarianAvailability record,
            AvailabilityFormViewModel? replacement = null)
        {
            if (!record.IsAvailable)
                return false;

            var oldStart =
                record.Date.ToDateTime(record.StartTime);

            var oldEnd =
                record.Date.ToDateTime(record.EndTime);

            var appointments = AppointmentService.ActiveReservations(_context)
                .Where(a =>
                    a.VeterinarianId == record.VeterinarianId &&
                    a.StartTime < oldEnd &&
                    a.EndTime > oldStart);

            if (replacement == null ||
                !replacement.IsAvailable)
            {
                return await appointments.AnyAsync();
            }

            var newStart = replacement.Date!.Value
                .ToDateTime(replacement.StartTime!.Value);

            var newEnd = replacement.Date!.Value
                .ToDateTime(replacement.EndTime!.Value);

            return await appointments.AnyAsync(a =>
                a.StartTime < newStart ||
                a.EndTime > newEnd);
        }
    }
}
