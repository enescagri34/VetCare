
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.Services;
using VetCare.ViewModels;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin)]
    public class VeterinariansController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;

        public VeterinariansController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment environment)
        {
            _context = context;
            _userManager = userManager;
            _environment = environment;
        }

        // READ - Veterinerleri listele
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var veterinarians = await _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.User)
                .Include(v => v.Clinic)
                .OrderBy(v => v.User.FirstName)
                .ThenBy(v => v.User.LastName)
                .ToListAsync();

            return View(veterinarians);
        }

        // CREATE - Oluşturma formu
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (!await _context.Clinics.AnyAsync())
                return RedirectToAction("Index", "Clinic");

            return View("Form", new VeterinarianFormViewModel());
        }

        // CREATE - Veteriner hesabı oluştur
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            VeterinarianFormViewModel model)
        {
            var clinic = await _context.Clinics
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            if (clinic == null)
                return RedirectToAction("Index", "Clinic");

            if (string.IsNullOrWhiteSpace(model.Email))
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "E-posta zorunludur.");
            }

            if (string.IsNullOrWhiteSpace(model.Password))
            {
                ModelState.AddModelError(
                    nameof(model.Password),
                    "Şifre zorunludur.");
            }

            if (!ModelState.IsValid)
                return View("Form", model);

            var email = model.Email!.Trim();

            if (await _userManager.FindByEmailAsync(email) != null)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Bu e-posta adresi zaten kullanılmaktadır.");

                return View("Form", model);
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            var user = new ApplicationUser
            {
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),
                UserName = email,
                Email = email,
                PhoneNumber = model.PhoneNumber,
                EmailConfirmed = _environment.IsDevelopment(),
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(
                user, model.Password!);

            if (!createResult.Succeeded)
            {
                AddIdentityErrors(createResult);

                return View("Form", model);
            }

            var roleResult = await _userManager.AddToRoleAsync(
                user, RoleNames.Veterinarian);

            if (!roleResult.Succeeded)
            {
                AddIdentityErrors(roleResult);

                return View("Form", model);
            }

            var veterinarian = new Veterinarian
            {
                UserId = user.Id,
                ClinicId = clinic.Id,
                Title = model.Title?.Trim(),
                Biography = model.Biography?.Trim(),
                IsActive = model.IsActive
            };

            _context.Veterinarians.Add(veterinarian);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Veteriner hesabı başarıyla oluşturuldu.";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE - Düzenleme formu
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var veterinarian = await _context.Veterinarians
                .AsNoTracking()
                .Include(v => v.User)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (veterinarian == null)
                return NotFound();

            var model = new VeterinarianFormViewModel
            {
                Id = veterinarian.Id,
                FirstName = veterinarian.User.FirstName,
                LastName = veterinarian.User.LastName,
                Email = veterinarian.User.Email,
                PhoneNumber = veterinarian.User.PhoneNumber,
                Title = veterinarian.Title,
                Biography = veterinarian.Biography,
                IsActive = veterinarian.IsActive
            };

            return View("Form", model);
        }

        // UPDATE - Veteriner bilgilerini güncelle
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, VeterinarianFormViewModel model)
        {
            var veterinarian = await _context.Veterinarians
                .Include(v => v.User)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (veterinarian == null)
                return NotFound();

            model.Id = id;
            model.Email = veterinarian.User.Email;
            model.Password = null;

            ModelState.Remove(nameof(model.Email));
            ModelState.Remove(nameof(model.Password));

            if (!ModelState.IsValid)
                return View("Form", model);

            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            if (!model.IsActive &&
                await AppointmentService.ActiveReservations(_context).AnyAsync(a => a.VeterinarianId == id))
            {
                ModelState.AddModelError("", "Aktif randevusu olan veteriner pasife alınamaz.");
                return View("Form", model);
            }

            veterinarian.User.FirstName =
                model.FirstName.Trim();

            veterinarian.User.LastName =
                model.LastName.Trim();

            veterinarian.User.PhoneNumber =
                model.PhoneNumber;

            var updateResult =
                await _userManager.UpdateAsync(veterinarian.User);

            if (!updateResult.Succeeded)
            {
                AddIdentityErrors(updateResult);

                return View("Form", model);
            }

            veterinarian.Title = model.Title?.Trim();
            veterinarian.Biography = model.Biography?.Trim();
            veterinarian.IsActive = model.IsActive;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Veteriner bilgileri başarıyla güncellendi.";

            return RedirectToAction(nameof(Index));
        }

        // DELETE - Veteriner ve kullanıcı hesabını sil
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var veterinarian = await _context.Veterinarians
                .Include(v => v.User)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (veterinarian == null)
                return NotFound();

            bool hasAppointments =
                await _context.Appointments.AnyAsync(
                    a => a.VeterinarianId == id);

            bool hasVaccinations =
                await _context.VaccinationRecords.AnyAsync(
                    v => v.VeterinarianId == id);

            if (hasAppointments || hasVaccinations)
            {
                TempData["ErrorMessage"] =
                    "Bu veterinere ait geçmiş kayıtlar bulunmaktadır. " +
                    "Silmek yerine pasif hale getiriniz.";

                return RedirectToAction(nameof(Index));
            }

            var user = veterinarian.User;

            var roles = await _userManager.GetRolesAsync(user);

            bool hasPets = await _context.Pets
                .AnyAsync(p => p.OwnerId == user.Id);

            if (hasPets || roles.Count != 1 ||
                !roles.Contains(RoleNames.Veterinarian))
            {
                TempData["ErrorMessage"] =
                    "Bu kullanıcı hesabı başka roller veya kayıtlarla ilişkilidir.";

                return RedirectToAction(nameof(Index));
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                _context.Veterinarians.Remove(veterinarian);

                await _context.SaveChangesAsync();

                var deleteResult =
                    await _userManager.DeleteAsync(user);

                if (!deleteResult.Succeeded)
                {
                    TempData["ErrorMessage"] =
                        string.Join(" ", deleteResult.Errors
                            .Select(e => e.Description));

                    return RedirectToAction(nameof(Index));
                }

                await transaction.CommitAsync();

                TempData["SuccessMessage"] =
                    "Veteriner hesabı başarıyla silindi.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Veteriner hesabı ilişkili kayıtlar nedeniyle silinemedi.";
            }

            return RedirectToAction(nameof(Index));
        }

        private void AddIdentityErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(
                    string.Empty, error.Description);
            }
        }
    }
}
