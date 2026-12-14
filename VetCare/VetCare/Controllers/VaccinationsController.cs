
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.ViewModels;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin + "," +
                       RoleNames.Veterinarian + "," +
                       RoleNames.Member)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class VaccinationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public VaccinationsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private bool IsAdmin =>
            User.IsInRole(RoleNames.Admin);

        private string? CurrentUserId =>
            _userManager.GetUserId(User);

        // Kullanıcının erişebileceği aşı kayıtları
        private IQueryable<VaccinationRecord> AccessibleRecords()
        {
            var query = _context.VaccinationRecords.AsQueryable();

            if (IsAdmin)
                return query;

            if (CurrentUserId == null)
                return query.Where(v => false);

            var userId = CurrentUserId;

            if (User.IsInRole(RoleNames.Member) &&
            !User.IsInRole(RoleNames.Veterinarian))
            {
                return query.Where(v =>
                    v.Pet.OwnerId == userId);
            }

            return query.Where(v =>
                v.Veterinarian.UserId == userId &&
                v.Veterinarian.IsActive);
        }

        // READ - Aşı kayıtlarını listele
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!IsAdmin &&
                User.IsInRole(RoleNames.Veterinarian) &&
                !await EligibleVeterinarians().AnyAsync())
            {
                return Forbid();
            }

            var records = await AccessibleRecords()
                .AsNoTracking()
                .Include(v => v.Pet)
                .ThenInclude(p => p.Owner)
                .Include(v => v.Veterinarian)
                .ThenInclude(v => v.User)
                .OrderByDescending(v => v.VaccinationDate)
                .ToListAsync();

            return View(records);
        }

        // CREATE - Formu göster
        [HttpGet]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Veterinarian)]
        public async Task<IActionResult> Create()
        {
            if (!IsAdmin &&
                !await EligibleVeterinarians().AnyAsync())
            {
                return Forbid();
            }

            var model = new VaccinationFormViewModel
            {
                VaccinationDate = DateOnly.FromDateTime(DateTime.Today)
            };

            await PopulateListsAsync(model);

            return View("Form", model);
        }

        // CREATE - Aşı kaydını oluştur
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Veterinarian)]
        public async Task<IActionResult> Create(
            VaccinationFormViewModel model)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.RepeatableRead);
            if (!IsAdmin &&
                !await EligibleVeterinarians().AnyAsync())
            {
                return Forbid();
            }

            model.Id = 0;

            if (!await EligiblePets()
                .AnyAsync(p => p.Id == model.PetId))
            {
                ModelState.AddModelError(
                    nameof(model.PetId),
                    "Bu hayvan için aşı kaydı oluşturamazsınız.");
            }

            if (!await EligibleVeterinarians()
                .AnyAsync(v => v.Id == model.VeterinarianId))
            {
                ModelState.AddModelError(
                    nameof(model.VeterinarianId),
                    "Geçersiz veteriner seçimi.");
            }

            ValidateDates(model);

            if (!ModelState.IsValid)
            {
                await PopulateListsAsync(model);

                return View("Form", model);
            }

            var record = new VaccinationRecord
            {
                PetId = model.PetId,
                VeterinarianId = model.VeterinarianId,
                VaccineName = model.VaccineName.Trim(),
                VaccinationDate = model.VaccinationDate!.Value,
                NextDoseDate = model.NextDoseDate,
                Notes = model.Notes?.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            _context.VaccinationRecords.Add(record);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Aşı kaydı başarıyla oluşturuldu.";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE - Düzenleme formu
        [HttpGet]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Veterinarian)]
        public async Task<IActionResult> Edit(int id)
        {
            var record = await AccessibleRecords()
                .AsNoTracking()
                .Include(v => v.Pet)
                .Include(v => v.Veterinarian)
                .ThenInclude(v => v.User)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (record == null)
                return NotFound();

            var model = new VaccinationFormViewModel
            {
                Id = record.Id,
                PetId = record.PetId,
                VeterinarianId = record.VeterinarianId,
                PetName = record.Pet.Name,
                VeterinarianName =
                    record.Veterinarian.User.FirstName + " " +
                    record.Veterinarian.User.LastName,
                VaccineName = record.VaccineName,
                VaccinationDate = record.VaccinationDate,
                NextDoseDate = record.NextDoseDate,
                Notes = record.Notes
            };

            return View("Form", model);
        }

        // UPDATE - Değişiklikleri kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Veterinarian)]
        public async Task<IActionResult> Edit(
            [FromRoute] int id, VaccinationFormViewModel model)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.RepeatableRead);
            var record = await AccessibleRecords()
                .Include(v => v.Pet)
                .Include(v => v.Veterinarian)
                .ThenInclude(v => v.User)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (record == null)
                return NotFound();

            model.Id = id;

            // Hayvan ve veteriner sonradan değiştirilemez.
            model.PetId = record.PetId;
            model.VeterinarianId = record.VeterinarianId;
            model.PetName = record.Pet.Name;

            model.VeterinarianName =
                record.Veterinarian.User.FirstName + " " +
                record.Veterinarian.User.LastName;

            ModelState.Remove(nameof(model.PetId));
            ModelState.Remove(nameof(model.VeterinarianId));

            ValidateDates(model);

            if (!ModelState.IsValid)
                return View("Form", model);

            record.VaccineName = model.VaccineName.Trim();
            record.VaccinationDate = model.VaccinationDate!.Value;
            record.NextDoseDate = model.NextDoseDate;
            record.Notes = model.Notes?.Trim();

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Aşı kaydı başarıyla güncellendi.";

            return RedirectToAction(nameof(Index));
        }

        // DELETE - Aşı kaydını sil
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> Delete(int id)
        {
            var record =
                await _context.VaccinationRecords.FindAsync(id);

            if (record == null)
                return NotFound();

            _context.VaccinationRecords.Remove(record);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Aşı kaydı başarıyla silindi.";

            return RedirectToAction(nameof(Index));
        }

        // Veterinerin aşı uygulayabileceği hayvanlar
        private IQueryable<Pet> EligiblePets()
        {
            var query = _context.Pets.AsQueryable();

            if (IsAdmin)
                return query;

            var userId = CurrentUserId;

            return query.Where(p =>
                _context.Appointments.Any(a =>
                    a.PetId == p.Id &&
                    a.Veterinarian.UserId == userId &&
                    a.Veterinarian.IsActive &&
                    (a.Status == AppointmentStatus.Approved ||
                     a.Status == AppointmentStatus.Completed)));
        }

        // Seçilebilecek aktif veterinerler
        private IQueryable<Veterinarian> EligibleVeterinarians()
        {
            var query = _context.Veterinarians
                .Where(v => v.IsActive);

            if (!IsAdmin)
            {
                var userId = CurrentUserId;

                query = query.Where(v => v.UserId == userId);
            }

            return query;
        }

        // Form listelerini doldur
        private async Task PopulateListsAsync(
            VaccinationFormViewModel model)
        {
            model.Pets = await EligiblePets()
                .AsNoTracking()
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = p.Name + " - " + p.Species +
                        " (" + p.Owner.FirstName + " " +
                        p.Owner.LastName + ")"
                })
                .ToListAsync();

            model.Veterinarians = await EligibleVeterinarians()
                .AsNoTracking()
                .OrderBy(v => v.User.FirstName)
                .Select(v => new SelectListItem
                {
                    Value = v.Id.ToString(),
                    Text = v.User.FirstName + " " +
                           v.User.LastName
                })
                .ToListAsync();

            if (!IsAdmin && model.Veterinarians.Count == 1)
            {
                model.VeterinarianId =
                    int.Parse(model.Veterinarians[0].Value!);
            }
        }

        // Aşı tarihlerini doğrula
        private void ValidateDates(
            VaccinationFormViewModel model)
        {
            var today =
                DateOnly.FromDateTime(DateTime.Today);

            if (model.VaccinationDate.HasValue &&
                model.VaccinationDate.Value > today)
            {
                ModelState.AddModelError(
                    nameof(model.VaccinationDate),
                    "Uygulanan aşının tarihi gelecekte olamaz.");
            }

            if (model.NextDoseDate.HasValue &&
                model.VaccinationDate.HasValue &&
                model.NextDoseDate.Value <=
                model.VaccinationDate.Value)
            {
                ModelState.AddModelError(
                    nameof(model.NextDoseDate),
                    "Sonraki doz tarihi aşı tarihinden sonra olmalıdır.");
            }
        }
    }
}
