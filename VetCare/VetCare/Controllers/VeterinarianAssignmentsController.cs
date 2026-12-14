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
    public class VeterinarianAssignmentsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VeterinarianAssignmentsController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        // GET - Mevcut eşleştirmeleri göster
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var veterinarian = await _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.User)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (veterinarian == null)
                return NotFound();

            var model = new VeterinarianAssignmentsViewModel
            {
                SelectedServiceIds =
                    await _context.VeterinarianServices
                        .Where(v => v.VeterinarianId == id)
                        .Select(v => v.ServiceId)
                        .ToListAsync(),

                SelectedSpecializationIds =
                    await _context.VeterinarianSpecializations
                        .Where(v => v.VeterinarianId == id)
                        .Select(v => v.SpecializationId)
                        .ToListAsync()
            };

            await PopulateModelAsync(model, veterinarian);

            return View(model);
        }

        // POST - Eşleştirmeleri kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            VeterinarianAssignmentsViewModel model)
        {
            var veterinarian = await _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.User)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (veterinarian == null)
                return NotFound();

            await PopulateModelAsync(model, veterinarian);

            var selectedServiceIds =
                (model.SelectedServiceIds ?? new List<int>())
                    .Distinct()
                    .ToList();

            var selectedSpecializationIds =
                (model.SelectedSpecializationIds ?? new List<int>())
                    .Distinct()
                    .ToList();

            var validServiceIds = model.Services
                .Select(s => s.Id)
                .ToHashSet();

            var validSpecializationIds = model.Specializations
                .Select(s => s.Id)
                .ToHashSet();

            // Başka kliniğe ait veya bulunmayan hizmetleri engelle
            if (selectedServiceIds.Any(
                id => !validServiceIds.Contains(id)))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Geçersiz hizmet seçimi yapıldı.");
            }

            // Bulunmayan uzmanlık alanlarını engelle
            if (selectedSpecializationIds.Any(
                id => !validSpecializationIds.Contains(id)))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Geçersiz uzmanlık seçimi yapıldı.");
            }

            if (!ModelState.IsValid)
                return View(model);

            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

            // Mevcut hizmet eşleştirmelerini getir
            var existingServices =
                await _context.VeterinarianServices
                    .Where(v => v.VeterinarianId == id)
                    .ToListAsync();

            // Seçimi kaldırılan hizmetleri sil
            var servicesToRemove = existingServices
                .Where(v =>
                    !selectedServiceIds.Contains(v.ServiceId))
                .ToList();

            var removedIds = servicesToRemove.Select(v => v.ServiceId).ToArray();
            if (removedIds.Length > 0 && await AppointmentService.ActiveReservations(_context)
                .AnyAsync(a => a.VeterinarianId == id && removedIds.Contains(a.ServiceId)))
            {
                ModelState.AddModelError("", "Aktif randevuda kullanılan hizmet eşleştirmesi kaldırılamaz.");
                return View(model);
            }

            _context.VeterinarianServices
                .RemoveRange(servicesToRemove);

            // Yeni seçilen hizmetleri ekle
            var existingServiceIds = existingServices
                .Select(v => v.ServiceId)
                .ToHashSet();

            foreach (var serviceId in selectedServiceIds)
            {
                if (!existingServiceIds.Contains(serviceId))
                {
                    _context.VeterinarianServices.Add(
                        new VeterinarianService
                        {
                            VeterinarianId = id,
                            ServiceId = serviceId
                        });
                }
            }

            // Mevcut uzmanlık eşleştirmelerini getir
            var existingSpecializations =
                await _context.VeterinarianSpecializations
                    .Where(v => v.VeterinarianId == id)
                    .ToListAsync();

            // Seçimi kaldırılan uzmanlıkları sil
            var specializationsToRemove =
                existingSpecializations
                    .Where(v =>
                        !selectedSpecializationIds
                            .Contains(v.SpecializationId))
                    .ToList();

            _context.VeterinarianSpecializations
                .RemoveRange(specializationsToRemove);

            // Yeni seçilen uzmanlıkları ekle
            var existingSpecializationIds =
                existingSpecializations
                    .Select(v => v.SpecializationId)
                    .ToHashSet();

            foreach (var specializationId
                     in selectedSpecializationIds)
            {
                if (!existingSpecializationIds
                    .Contains(specializationId))
                {
                    _context.VeterinarianSpecializations.Add(
                        new VeterinarianSpecialization
                        {
                            VeterinarianId = id,
                            SpecializationId = specializationId
                        });
                }
            }

            try
            {
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] =
                    "Veteriner eşleştirmeleri başarıyla güncellendi.";

                return RedirectToAction(
                    "Index", "Veterinarians");
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Eşleştirmeler kaydedilemedi. Lütfen tekrar deneyiniz.");

                return View(model);
            }
        }

        // Form için gerekli verileri hazırla
        private async Task PopulateModelAsync(
            VeterinarianAssignmentsViewModel model,
            Veterinarian veterinarian)
        {
            model.VeterinarianId = veterinarian.Id;

            model.VeterinarianName =
                veterinarian.User.FirstName + " " +
                veterinarian.User.LastName;

            model.Title = veterinarian.Title;

            model.Services = await _context.Services
                .AsNoTracking()
                .Where(s => s.ClinicId == veterinarian.ClinicId)
                .OrderBy(s => s.Name)
                .Select(s => new AssignmentOption
                {
                    Id = s.Id,
                    Name = s.Name,
                    IsActive = s.IsActive
                })
                .ToListAsync();

            model.Specializations =
                await _context.Specializations
                    .AsNoTracking()
                    .OrderBy(s => s.Name)
                    .Select(s => new AssignmentOption
                    {
                        Id = s.Id,
                        Name = s.Name
                    })
                    .ToListAsync();
        }
    }
}
