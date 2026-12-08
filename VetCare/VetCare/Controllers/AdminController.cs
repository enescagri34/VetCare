
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.ViewModels;

namespace VetCare.Controllers
{
    [Authorize(Roles = RoleNames.Admin)]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var model = new AdminDashboardViewModel
            {
                TotalUsers =
                    await _context.Users.CountAsync(),

                TotalVeterinarians =
                    await _context.Veterinarians.CountAsync(),

                TotalPets =
                    await _context.Pets.CountAsync(),

                TotalServices =
                    await _context.Services.CountAsync(),

                TotalAppointments =
                    await _context.Appointments.CountAsync(),

                PendingAppointments =
                    await _context.Appointments.CountAsync(a =>
                        a.Status == AppointmentStatus.Pending),

                ApprovedAppointments =
                    await _context.Appointments.CountAsync(a =>
                        a.Status == AppointmentStatus.Approved),

                CompletedAppointments =
                    await _context.Appointments.CountAsync(a =>
                        a.Status == AppointmentStatus.Completed),

                RejectedAppointments =
                    await _context.Appointments.CountAsync(a =>
                        a.Status == AppointmentStatus.Rejected),

                TotalVaccinations =
                    await _context.VaccinationRecords.CountAsync(),

                TotalRevenue =
                    await _context.Appointments
                        .Where(a =>
                            a.Status == AppointmentStatus.Completed)
                        .SumAsync(a => (decimal?)a.Price) ?? 0m
            };

            return View(model);
        }
    }
}
