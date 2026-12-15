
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
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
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

        private IQueryable<Appointment> VisibleAppointments() =>
            _appointmentService.AccessibleAppointments(User)
                .Include(a => a.Pet).ThenInclude(p => p.Owner)
                .Include(a => a.Service)
                .Include(a => a.Veterinarian).ThenInclude(v => v.User);

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var appointments = await VisibleAppointments()
                .OrderByDescending(a => a.StartTime)
                .Select(a => new
                {
                    Appointment = a,
                    HasExamination = a.Status == AppointmentStatus.Completed &&
                        _context.ExaminationRecords.Any(e => e.AppointmentId == a.Id)
                })
                .ToListAsync();

            var now = DateTime.Now;
            return View(appointments.Select(a => new AppointmentViewModel(
                a.Appointment,
                AppointmentService.AllowedTransitions(User, a.Appointment, now),
                a.HasExamination)).ToList());
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var appointment = await VisibleAppointments().SingleOrDefaultAsync(a => a.Id == id);
            if (appointment == null)
                return NotFound();

            var examination = appointment.Status == AppointmentStatus.Completed
                ? await _context.ExaminationRecords.AsNoTracking()
                    .SingleOrDefaultAsync(e => e.AppointmentId == id)
                : null;

            return View(new AppointmentViewModel(appointment,
                AppointmentService.AllowedTransitions(User, appointment, DateTime.Now),
                examination != null, examination));
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Veterinarian)]
        public Task<IActionResult> Approve(int id) =>
            ChangeStatusAsync(id, AppointmentStatus.Pending, AppointmentStatus.Approved);

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Veterinarian)]
        public Task<IActionResult> Reject(int id, [FromForm] string? rejectionReason) =>
            ChangeStatusAsync(id, AppointmentStatus.Pending, AppointmentStatus.Rejected, rejectionReason);

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> Cancel(int id, [FromForm] AppointmentStatus? expectedStatus)
        {
            if (expectedStatus is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
                return Task.FromResult<IActionResult>(BadRequest("Geçersiz randevu durumu."));

            return ChangeStatusAsync(id, expectedStatus.Value, AppointmentStatus.Cancelled);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Veterinarian)]
        public Task<IActionResult> Complete(int id) =>
            ChangeStatusAsync(id, AppointmentStatus.Approved, AppointmentStatus.Completed);

        private async Task<IActionResult> ChangeStatusAsync(
            int id, AppointmentStatus expectedStatus, AppointmentStatus target, string? reason = null)
        {
            if (!ModelState.IsValid || id <= 0)
                return BadRequest("Geçersiz randevu bilgisi.");

            var result = await _appointmentService.ChangeStatusAsync(
                User, id, expectedStatus, target, reason);

            if (result.Success)
            {
                TempData["SuccessMessage"] = target switch
                {
                    AppointmentStatus.Approved => "Randevu onaylandı.",
                    AppointmentStatus.Rejected => "Randevu reddedildi.",
                    AppointmentStatus.Completed => "Randevu tamamlandı.",
                    _ => "Randevu iptal edildi."
                };
            }
            else
            {
                TempData["ErrorMessage"] = result.Error;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet, Authorize(Roles = ApiAccess.Owners)]
        public async Task<IActionResult> Edit(int id)
        {
            var a = await _appointmentService.AccessibleAppointments(User).SingleOrDefaultAsync(a => a.Id == id);
            if (a == null) return NotFound();
            if (!AppointmentService.CanEdit(a)) return Conflict("Randevu düzenlemeye kapalı.");
            var model = new AppointmentFormViewModel
            {
                EditingId = id, Version = AppointmentService.Version(a), PetId = a.PetId, ServiceId = a.ServiceId,
                VeterinarianId = a.VeterinarianId, Date = DateOnly.FromDateTime(a.StartTime),
                StartTime = a.StartTime, OwnerNotes = a.OwnerNotes
            };
            await PopulateListsAsync(model);
            return View("Create", model);
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = ApiAccess.Owners)]
        public async Task<IActionResult> Edit([FromRoute] int id, AppointmentFormViewModel model, CancellationToken ct)
        {
            if (model.StartTime.HasValue && DateOnly.FromDateTime(model.StartTime.Value) != model.Date)
                ModelState.AddModelError(nameof(model.StartTime), "Tarih ve saat uyuşmuyor.");
            if (ModelState.IsValid)
            {
                var result = await _appointmentService.EditAsync(User, id, model.Version, model.PetId,
                    model.VeterinarianId, model.ServiceId, model.StartTime!.Value, model.OwnerNotes, ct);
                if (result.Success)
                {
                    TempData["SuccessMessage"] = "Randevu güncellendi.";
                    return RedirectToAction(nameof(Index));
                }
                if (result.Code == AppointmentError.NotFound) return NotFound();
                if (result.Code is AppointmentError.ConcurrentChange or AppointmentError.SlotUnavailable)
                    Response.StatusCode = StatusCodes.Status409Conflict;
                ModelState.AddModelError("", result.Error!);
            }
            model.EditingId = id;
            await PopulateListsAsync(model);
            return View("Create", model);
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> Delete([FromRoute] int id, [FromForm] bool confirm, CancellationToken ct)
        {
            if (!confirm) return BadRequest("Silme onayı gereklidir.");
            var result = await _appointmentService.DeleteAsync(User, id, ct);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Error ?? "Randevu silindi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet, Authorize(Roles = ApiAccess.Owners)]
        public async Task<IActionResult> Doctors(int serviceId, CancellationToken ct)
        {
            if (serviceId <= 0) return BadRequest();
            return Json(await _context.VeterinarianServices.AsNoTracking()
                .Where(l => l.ServiceId == serviceId && l.Service.IsActive && l.Service.Clinic.IsActive &&
                    l.Veterinarian.IsActive && l.Veterinarian.ClinicId == l.Service.ClinicId)
                .OrderBy(l => l.Veterinarian.User.FirstName).ThenBy(l => l.VeterinarianId)
                .Select(l => new { id = l.VeterinarianId,
                    name = l.Veterinarian.User.FirstName + " " + l.Veterinarian.User.LastName })
                .ToListAsync(ct));
        }

        // CREATE - Randevu formu
        [HttpGet]
        [Authorize(Roles = RoleNames.Admin + "," +
                           RoleNames.Member)]
        public async Task<IActionResult> Create()
        {
            var model = new AppointmentFormViewModel { Date = DateOnly.FromDateTime(DateTime.Today.AddDays(1)) };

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
                    User,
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
            DateOnly? date, int? editingId, CancellationToken ct)
        {
            if (!date.HasValue ||
                serviceId <= 0 ||
                veterinarianId <= 0)
            {
                return BadRequest("Geçersiz seçim.");
            }

            var slots = editingId.HasValue
                ? await _appointmentService.EditSlotsAsync(User, editingId.Value, serviceId, veterinarianId, date.Value, ct)
                : await _appointmentService.GetAvailableSlotsAsync(serviceId, veterinarianId, date.Value, ct);
            if (slots == null) return NotFound();

            return Json(slots.Select(s => new
            {
                value = s.StartTime.ToString(
                    "yyyy-MM-ddTHH:mm:ss",
                    CultureInfo.InvariantCulture),

                endMinuteOfDay = s.EndTime.Hour * 60 + s.EndTime.Minute,
                text = s.StartTime.ToString(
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


        }
    }
}
