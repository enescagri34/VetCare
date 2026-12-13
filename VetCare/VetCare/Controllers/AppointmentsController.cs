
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
    [Authorize(Roles = RoleNames.Admin + "," +
                       RoleNames.Member + "," +
                       RoleNames.Veterinarian)]
    public class AppointmentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AppointmentService _appointmentService;
        private readonly UserManager<ApplicationUser> _userManager;

        public AppointmentsController(
            ApplicationDbContext context,
            AppointmentService appointmentService,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _appointmentService = appointmentService;
            _userManager = userManager;
        }

        private bool IsAdmin =>
            User.IsInRole(RoleNames.Admin);

        private string? CurrentUserId =>
            _userManager.GetUserId(User);

        // Rol ve sahiplik bazlı randevu sorgusu
        private IQueryable<Appointment> AccessibleAppointments()
        {
            var query = _context.Appointments.AsQueryable();

            if (IsAdmin)
                return query;

            var userId = CurrentUserId;

            if (userId == null)
                return query.Where(a => false);

            if (User.IsInRole(RoleNames.Veterinarian))
            {
                return query.Where(a =>
                    a.Veterinarian.UserId == userId &&
                    a.Veterinarian.IsActive);
            }

            return query.Where(a =>
                a.Pet.OwnerId == userId);
        }

        // READ - Randevuları listele
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var appointments =
                await AccessibleAppointments()
                    .AsNoTracking()
                    .Include(a => a.Pet)
                    .ThenInclude(p => p.Owner)
                    .Include(a => a.Service)
                    .Include(a => a.Veterinarian)
                    .ThenInclude(v => v.User)
                    .OrderByDescending(a => a.StartTime)
                    .ToListAsync();

            return View(appointments);
        }

        // CREATE - Randevu formu
        [HttpGet]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Member)]
        public async Task<IActionResult> Create()
        {
            var model = new AppointmentFormViewModel();

            await PopulateListsAsync(model);

            return View(model);
        }

        // CREATE - Randevuyu kaydet
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Member)]
        public async Task<IActionResult> Create(
            AppointmentFormViewModel model)
        {
            if (CurrentUserId == null)
                return Forbid();

            if (model.Date.HasValue &&
                model.StartTime.HasValue &&
                DateOnly.FromDateTime(model.StartTime.Value)
                    != model.Date.Value)
            {
                ModelState.AddModelError(
                    nameof(model.StartTime),
                    "Randevu tarihi ve saati uyuşmuyor.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateListsAsync(model);
                return View(model);
            }

            var result =
                await _appointmentService.CreateAsync(
                    CurrentUserId,
                    IsAdmin,
                    model.PetId,
                    model.VeterinarianId,
                    model.ServiceId,
                    model.StartTime!.Value,
                    model.OwnerNotes);

            if (!result.Success)
            {
                ModelState.AddModelError(
                    string.Empty,
                    result.Error ?? "Randevu oluşturulamadı.");

                await PopulateListsAsync(model);

                return View(model);
            }

            TempData["SuccessMessage"] =
                "Randevu talebiniz oluşturuldu. Onay bekleniyor.";

            return RedirectToAction(nameof(Index));
        }

        // AJAX - Uygun saatleri JSON olarak getir
        [HttpGet]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Member)]
        public async Task<IActionResult> Slots(
            int serviceId,
            int veterinarianId,
            DateOnly? date)
        {
            if (!date.HasValue ||
                serviceId <= 0 ||
                veterinarianId <= 0)
            {
                return BadRequest("Geçersiz seçim.");
            }

            var slots =
                await _appointmentService.GetAvailableSlotsAsync(
                    serviceId,
                    veterinarianId,
                    date.Value);

            return Json(slots.Select(s => new
            {
                value = s.ToString(
                    "yyyy-MM-ddTHH:mm:ss",
                    CultureInfo.InvariantCulture),

                text = s.ToString(
                    "HH:mm",
                    CultureInfo.InvariantCulture)
            }));
        }

        // Form seçimlerini veritabanından hazırla
        private async Task PopulateListsAsync(
            AppointmentFormViewModel model)
        {
            var pets = _context.Pets.AsNoTracking();

            if (!IsAdmin)
            {
                var userId = CurrentUserId;

                pets = pets.Where(p => p.OwnerId == userId);
            }

            model.Pets = await pets
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = p.Name + " - " + p.Species +
                           " (" + p.Owner.FirstName + " " +
                           p.Owner.LastName + ")"
                })
                .ToListAsync();

            var services = await _context.Services
                .AsNoTracking()
                .Where(s => s.IsActive && s.Clinic.IsActive)
                .OrderBy(s => s.Name)
                .ToListAsync();

            model.Services = services
                .Select(s => new SelectListItem
                {
                    Value = s.Id.ToString(),
                    Text = $"{s.Name} - {s.DurationMinutes} dk - " +
                           $"{s.Price:N2} TL"
                })
                .ToList();

            model.Veterinarians =
                await _context.Veterinarians
                    .AsNoTracking()
                    .Where(v => v.IsActive && v.Clinic.IsActive)
                    .OrderBy(v => v.User.FirstName)
                    .Select(v => new SelectListItem
                    {
                        Value = v.Id.ToString(),
                        Text = v.User.FirstName + " " +
                               v.User.LastName
                    })
                    .ToListAsync();
        }
    }
}
