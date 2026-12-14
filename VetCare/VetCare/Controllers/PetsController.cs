using System.Globalization;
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
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Member)]
    public class PetsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PetsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private bool IsAdmin =>
            User.IsInRole(RoleNames.Admin);

        // Kullanıcının erişebileceği hayvanlar
        private IQueryable<Pet> AccessiblePets()
        {
            var query = _context.Pets.AsQueryable();

            if (!IsAdmin)
            {
                var userId = _userManager.GetUserId(User);

                query = query.Where(p => p.OwnerId == userId);
            }

            return query;
        }

        // READ - Hayvanları listele
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var pets = await AccessiblePets()
                .AsNoTracking()
                .Include(p => p.Owner)
                .OrderBy(p => p.Name)
                .ToListAsync();

            return View(pets);
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> History(int id, [FromServices] PetHistoryService history)
        {
            var model = await history.GetAsync(User, id);
            return model == null ? NotFound() : View(model);
        }

        // CREATE - Ekleme formu
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new PetFormViewModel();

            await PopulateOwnersAsync(model);

            return View("Form", model);
        }

        // CREATE - Hayvanı kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            PetFormViewModel model)
        {
            string? ownerId;

            if (IsAdmin)
            {
                ownerId = model.OwnerId;

                var owner = string.IsNullOrWhiteSpace(ownerId)
                    ? null
                    : await _userManager.FindByIdAsync(ownerId);

                if (owner == null ||
                    !await _userManager.IsInRoleAsync(
                        owner, RoleNames.Member))
                {
                    ModelState.AddModelError(
                        nameof(model.OwnerId),
                        "Geçerli bir hayvan sahibi seçiniz.");
                }
            }
            else
            {
                ownerId = _userManager.GetUserId(User);

                ModelState.Remove(nameof(model.OwnerId));

                if (ownerId == null)
                    return Forbid();
            }

            ValidatePet(model, out decimal weight);

            if (!ModelState.IsValid)
            {
                await PopulateOwnersAsync(model);
                return View("Form", model);
            }

            var pet = new Pet
            {
                Name = model.Name.Trim(),
                Species = model.Species.Trim(),
                Breed = model.Breed.Trim(),
                BirthDate = model.BirthDate!.Value,
                Weight = weight,
                Gender = model.Gender,
                PhotoUrl = model.PhotoUrl?.Trim(),
                OwnerId = ownerId!,
                CreatedAt = DateTime.UtcNow
            };

            _context.Pets.Add(pet);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Evcil hayvan başarıyla kaydedildi.";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE - Düzenleme formu
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var pet = await AccessiblePets()
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pet == null)
                return NotFound();

            var model = new PetFormViewModel
            {
                Id = pet.Id,
                Name = pet.Name,
                Species = pet.Species,
                Breed = pet.Breed,
                BirthDate = pet.BirthDate,
                Weight = pet.Weight.ToString(
                    "0.00", CultureInfo.InvariantCulture),
                Gender = pet.Gender,
                PhotoUrl = pet.PhotoUrl,
                OwnerId = pet.OwnerId
            };

            return View("Form", model);
        }

        // UPDATE - Bilgileri güncelle
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, PetFormViewModel model)
        {
            var pet = await AccessiblePets()
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pet == null)
                return NotFound();

            model.Id = pet.Id;
            model.OwnerId = pet.OwnerId;

            ModelState.Remove(nameof(model.OwnerId));

            ValidatePet(model, out decimal weight);

            if (!ModelState.IsValid)
                return View("Form", model);

            pet.Name = model.Name.Trim();
            pet.Species = model.Species.Trim();
            pet.Breed = model.Breed.Trim();
            pet.BirthDate = model.BirthDate!.Value;
            pet.Weight = weight;
            pet.Gender = model.Gender;
            pet.PhotoUrl = model.PhotoUrl?.Trim();

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Evcil hayvan bilgileri güncellendi.";

            return RedirectToAction(nameof(Index));
        }

        // DELETE - Hayvanı sil
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var pet = await AccessiblePets()
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pet == null)
                return NotFound();

            bool hasAppointments =
                await _context.Appointments.AnyAsync(
                    a => a.PetId == id);

            bool hasVaccinations =
                await _context.VaccinationRecords.AnyAsync(
                    v => v.PetId == id);

            if (hasAppointments || hasVaccinations)
            {
                TempData["ErrorMessage"] =
                    "Bu hayvana ait sağlık veya randevu " +
                    "kayıtları bulunduğu için silinemez.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.Pets.Remove(pet);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Evcil hayvan başarıyla silindi.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Hayvan ilişkili kayıtlar nedeniyle silinemedi.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Form doğrulama
        private void ValidatePet(
            PetFormViewModel model,
            out decimal weight)
        {
            bool validWeight = decimal.TryParse(
                model.Weight?.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out weight);

            if (!validWeight ||
                weight < 0.01m ||
                weight > 1000m)
            {
                ModelState.AddModelError(
                    nameof(model.Weight),
                    "Ağırlık 0,01 ile 1000 kg arasında olmalıdır.");
            }

            if (model.BirthDate.HasValue &&
                model.BirthDate.Value >
                    DateOnly.FromDateTime(DateTime.Today))
            {
                ModelState.AddModelError(
                    nameof(model.BirthDate),
                    "Doğum tarihi gelecekte olamaz.");
            }

            if (!string.IsNullOrWhiteSpace(model.Gender) &&
                model.Gender != "Erkek" &&
                model.Gender != "Dişi" &&
                model.Gender != "Bilinmiyor")
            {
                ModelState.AddModelError(
                    nameof(model.Gender),
                    "Geçerli bir cinsiyet seçiniz.");
            }
        }

        // Admin için üye listesi
        private async Task PopulateOwnersAsync(
            PetFormViewModel model)
        {
            if (!IsAdmin)
                return;

            var members =
                await _userManager.GetUsersInRoleAsync(
                    RoleNames.Member);

            model.Owners = members
                .OrderBy(u => u.FirstName)
                .ThenBy(u => u.LastName)
                .Select(u => new SelectListItem
                {
                    Value = u.Id,
                    Text = $"{u.FirstName} {u.LastName} ({u.Email})"
                })
                .ToList();
        }
    }
}
