using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.Services;
using VetCare.ViewModels;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin)]
    public class ServicesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ServicesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // READ - Hizmetleri listele
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var clinicId = await GetClinicIdAsync();

            if (clinicId == null)
                return RedirectToAction("Index", "Clinic");

            var services = await _context.Services
                .AsNoTracking()
                .Where(s => s.ClinicId == clinicId.Value)
                .OrderBy(s => s.Name)
                .ToListAsync();

            return View(services);
        }

        // CREATE - Formu göster
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (await GetClinicIdAsync() == null)
                return RedirectToAction("Index", "Clinic");

            return View("Form", new ServiceFormViewModel());
        }

        // CREATE - Yeni hizmet kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            ServiceFormViewModel model)
        {
            var clinicId = await GetClinicIdAsync();

            if (clinicId == null)
                return RedirectToAction("Index", "Clinic");

            model.Id = 0;

            TryReadPrice(model.Price, out decimal price);

            if (!ModelState.IsValid)
                return View("Form", model);

            var service = new Service
            {
                Name = model.Name.Trim(),
                Description = model.Description?.Trim(),
                DurationMinutes = model.DurationMinutes!.Value,
                Price = price,
                IsActive = model.IsActive,
                ClinicId = clinicId.Value
            };

            _context.Services.Add(service);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Hizmet başarıyla oluşturuldu.";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE - Düzenleme formunu göster
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var clinicId = await GetClinicIdAsync();

            var service = await _context.Services
                .AsNoTracking()
                .FirstOrDefaultAsync(s =>
                    s.Id == id &&
                    s.ClinicId == clinicId);

            if (service == null)
                return NotFound();

            var model = new ServiceFormViewModel
            {
                Id = service.Id,
                Name = service.Name,
                Description = service.Description,
                DurationMinutes = service.DurationMinutes,
                Price = service.Price.ToString(
                    "0.00", CultureInfo.InvariantCulture),
                IsActive = service.IsActive
            };

            return View("Form", model);
        }

        // UPDATE - Değişiklikleri kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, ServiceFormViewModel model)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            var clinicId = await GetClinicIdAsync();

            var service = await _context.Services
                .FirstOrDefaultAsync(s =>
                    s.Id == id &&
                    s.ClinicId == clinicId);

            if (service == null)
                return NotFound();

            model.Id = id;

            TryReadPrice(model.Price, out decimal price);

            if (!ModelState.IsValid)
                return View("Form", model);

            if (((service.IsActive && !model.IsActive) || model.DurationMinutes != service.DurationMinutes) &&
                await AppointmentService.ActiveReservations(_context).AnyAsync(a => a.ServiceId == id))
            {
                ModelState.AddModelError("", "Aktif randevusu olan hizmet kapatılamaz veya süresi değiştirilemez.");
                return View("Form", model);
            }

            service.Name = model.Name.Trim();
            service.Description = model.Description?.Trim();
            service.DurationMinutes =
                model.DurationMinutes!.Value;
            service.Price = price;
            service.IsActive = model.IsActive;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Hizmet başarıyla güncellendi.";

            return RedirectToAction(nameof(Index));
        }

        // DELETE - Hizmeti sil
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var clinicId = await GetClinicIdAsync();

            var service = await _context.Services
                .FirstOrDefaultAsync(s =>
                    s.Id == id &&
                    s.ClinicId == clinicId);

            if (service == null)
                return NotFound();

            // Randevu geçmişini koru
            var hasAppointments =
                await _context.Appointments.AnyAsync(
                    a => a.ServiceId == id);

            if (hasAppointments)
            {
                TempData["ErrorMessage"] =
                    "Bu hizmete ait randevular bulunmaktadır. " +
                    "Silmek yerine hizmeti pasif hale getiriniz.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.Services.Remove(service);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Hizmet başarıyla silindi.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Hizmet silinemedi. İlişkili kayıtları kontrol ediniz.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Sistemdeki kliniğin ID değerini getir
        private async Task<int?> GetClinicIdAsync()
        {
            return await _context.Clinics
                .OrderBy(c => c.Id)
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync();
        }

        // Türkçe ve İngilizce ondalık sayı girişini destekle
        private bool TryReadPrice(
            string? input, out decimal price)
        {
            bool valid = decimal.TryParse(
                input?.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out price);

            if (!valid || price < 0 || price > 1000000)
            {
                ModelState.AddModelError(
                    nameof(ServiceFormViewModel.Price),
                    "Ücret 0 ile 1.000.000 TL arasında olmalıdır.");

                return false;
            }

            return true;
        }
    }
}
