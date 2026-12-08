using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin)]
    public class ClinicController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ClinicController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Klinik bilgilerini görüntüle
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var clinic = await _context.Clinics
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            return View(clinic ?? new Clinic());
        }

        // Klinik bilgilerini oluştur veya güncelle
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(
            [Bind("Name,Address,PhoneNumber,Email,IsActive")]
            Clinic model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var clinic = await _context.Clinics
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            if (clinic == null)
            {
                _context.Clinics.Add(model);
            }
            else
            {
                clinic.Name = model.Name;
                clinic.Address = model.Address;
                clinic.PhoneNumber = model.PhoneNumber;
                clinic.Email = model.Email;
                clinic.IsActive = model.IsActive;
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Klinik bilgileri başarıyla kaydedildi.";

            return RedirectToAction(nameof(Index));
        }
    }
}
