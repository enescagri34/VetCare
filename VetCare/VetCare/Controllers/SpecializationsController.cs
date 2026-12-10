
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin)]
    public class SpecializationsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SpecializationsController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        // READ - Uzmanlık alanlarını listele
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var specializations = await _context.Specializations
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .ToListAsync();

            ViewBag.VeterinarianCounts =
                await _context.VeterinarianSpecializations
                    .GroupBy(v => v.SpecializationId)
                    .Select(g => new
                    {
                        Id = g.Key,
                        Count = g.Count()
                    })
                    .ToDictionaryAsync(x => x.Id, x => x.Count);

            return View(specializations);
        }

        // CREATE - Ekleme formu
        [HttpGet]
        public IActionResult Create()
        {
            return View("Form", new Specialization());
        }

        // CREATE - Yeni uzmanlık kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Description")] Specialization model)
        {
            await ValidateNameAsync(model);

            if (!ModelState.IsValid)
                return View("Form", model);

            model.Name = model.Name.Trim();
            model.Description = model.Description?.Trim();

            _context.Specializations.Add(model);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Uzmanlık alanı başarıyla oluşturuldu.";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE - Düzenleme formu
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var specialization =
                await _context.Specializations
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == id);

            if (specialization == null)
                return NotFound();

            return View("Form", specialization);
        }

        // UPDATE - Değişiklikleri kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Name,Description")] Specialization model)
        {
            var specialization =
                await _context.Specializations.FindAsync(id);

            if (specialization == null)
                return NotFound();

            model.Id = id;

            await ValidateNameAsync(model);

            if (!ModelState.IsValid)
                return View("Form", model);

            specialization.Name = model.Name.Trim();

            specialization.Description =
                model.Description?.Trim();

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Uzmanlık alanı başarıyla güncellendi.";

            return RedirectToAction(nameof(Index));
        }

        // DELETE - Uzmanlık alanını sil
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var specialization =
                await _context.Specializations.FindAsync(id);

            if (specialization == null)
                return NotFound();

            bool isAssigned =
                await _context.VeterinarianSpecializations
                    .AnyAsync(v => v.SpecializationId == id);

            if (isAssigned)
            {
                TempData["ErrorMessage"] =
                    "Bu uzmanlık alanı veterinerlere atanmıştır. " +
                    "Önce ilgili eşleştirmeleri kaldırınız.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.Specializations.Remove(specialization);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Uzmanlık alanı başarıyla silindi.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Uzmanlık alanı silinemedi.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Tekrarlanan uzmanlık isimlerini kontrol et
        private async Task ValidateNameAsync(
            Specialization model)
        {
            if (string.IsNullOrWhiteSpace(model.Name))
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Uzmanlık adı zorunludur.");

                return;
            }

            string name = model.Name.Trim();

            bool exists =
                await _context.Specializations.AnyAsync(s =>
                    s.Name == name && s.Id != model.Id);

            if (exists)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Bu uzmanlık alanı zaten mevcut.");
            }
        }
    }
}
