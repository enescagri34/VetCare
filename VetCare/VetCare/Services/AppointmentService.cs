
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;

namespace VetCare.Services
{
    public class AppointmentService
    {
        private readonly ApplicationDbContext _context;

        public AppointmentService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Uygun randevu saatlerini getir
        public async Task<List<DateTime>> GetAvailableSlotsAsync(
            int serviceId,
            int veterinarianId,
            DateOnly date)
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);

            if (date < today || date > today.AddDays(90))
                return new List<DateTime>();

            var service = await _context.Services
                .AsNoTracking()
                .Include(s => s.Clinic)
                .FirstOrDefaultAsync(s =>
                    s.Id == serviceId &&
                    s.IsActive &&
                    s.Clinic.IsActive);

            if (service == null ||
                service.DurationMinutes < 5 ||
                service.DurationMinutes > 480)
            {
                return new List<DateTime>();
            }

            bool validVeterinarian =
                await _context.Veterinarians.AnyAsync(v =>
                    v.Id == veterinarianId &&
                    v.IsActive &&
                    v.ClinicId == service.ClinicId);

            if (!validVeterinarian)
                return new List<DateTime>();

            bool canProvideService =
                await _context.VeterinarianServices.AnyAsync(v =>
                    v.VeterinarianId == veterinarianId &&
                    v.ServiceId == serviceId);

            if (!canProvideService)
                return new List<DateTime>();

            var day = date.DayOfWeek;

            var clinicHours =
                await _context.ClinicWorkingHours
                    .AsNoTracking()
                    .FirstOrDefaultAsync(h =>
                        h.ClinicId == service.ClinicId &&
                        h.DayOfWeek == day);

            if (clinicHours == null || clinicHours.IsClosed)
                return new List<DateTime>();

            var availability =
                await _context.VeterinarianAvailabilities
                    .AsNoTracking()
                    .Where(a =>
                        a.VeterinarianId == veterinarianId &&
                        a.Date == date &&
                        a.IsAvailable)
                    .ToListAsync();

            var dayStart = date.ToDateTime(TimeOnly.MinValue);
            var dayEnd = dayStart.AddDays(1);

            var appointments = await _context.Appointments
                .AsNoTracking()
                .Where(a =>
                    a.VeterinarianId == veterinarianId &&
                    (a.Status == AppointmentStatus.Pending ||
                     a.Status == AppointmentStatus.Approved) &&
                    a.StartTime < dayEnd &&
                    a.EndTime > dayStart)
                .Select(a => new
                {
                    a.StartTime,
                    a.EndTime
                })
                .ToListAsync();

            var opening =
                date.ToDateTime(clinicHours.OpeningTime);

            var closing =
                date.ToDateTime(clinicHours.ClosingTime);

            var slots = new List<DateTime>();

            // Her 15 dakikada bir başlangıç saati üret
            for (var start = opening;
                 start.AddMinutes(service.DurationMinutes) <= closing;
                 start = start.AddMinutes(15))
            {
                if (start <= now)
                    continue;

                var end = start.AddMinutes(
                    service.DurationMinutes);

                // Randevunun tamamı tek bir müsaitlik
                // aralığının içerisinde olmalıdır.
                bool veterinarianAvailable =
                    availability.Any(a =>
                        date.ToDateTime(a.StartTime) <= start &&
                        date.ToDateTime(a.EndTime) >= end);

                if (!veterinarianAvailable)
                    continue;

                bool overlap = appointments.Any(a =>
                    a.StartTime < end &&
                    a.EndTime > start);

                if (!overlap)
                    slots.Add(start);
            }

            return slots;
        }

        // Randevu oluştur
        public async Task<AppointmentResult> CreateAsync(
            string currentUserId,
            bool isAdmin,
            int petId,
            int veterinarianId,
            int serviceId,
            DateTime startTime,
            string? ownerNotes)
        {
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return new AppointmentResult(
                    false, "Geçerli kullanıcı bulunamadı.");
            }

            if (ownerNotes?.Length > 500)
            {
                return new AppointmentResult(
                    false, "Notlar en fazla 500 karakter olabilir.");
            }

            // Saatler kliniğin yerel saati olarak saklanır.
            if (startTime.Kind == DateTimeKind.Utc)
            {
                return new AppointmentResult(
                    false, "Klinik yerel saatini kullanınız.");
            }

            try
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable);

                // Hayvan sahipliği kontrolü
                bool validPet = await _context.Pets.AnyAsync(p =>
                    p.Id == petId &&
                    (isAdmin || p.OwnerId == currentUserId));

                if (!validPet)
                {
                    return new AppointmentResult(
                        false, "Geçerli bir evcil hayvan seçiniz.");
                }

                var service = await _context.Services
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s =>
                        s.Id == serviceId && s.IsActive);

                if (service == null)
                {
                    return new AppointmentResult(
                        false, "Hizmet bulunamadı.");
                }

                var date = DateOnly.FromDateTime(startTime);

                // Tüm klinik, hizmet, veteriner ve
                // müsaitlik kontrollerini tekrar gerçekleştir.
                var availableSlots =
                    await GetAvailableSlotsAsync(
                        serviceId, veterinarianId, date);

                if (!availableSlots.Contains(startTime))
                {
                    return new AppointmentResult(
                        false,
                        "Seçilen saat uygun değil veya artık dolu.");
                }

                var endTime = startTime.AddMinutes(
                    service.DurationMinutes);

                // Aynı hayvan başka veterinere aynı anda
                // randevu alamaz.
                bool petOverlap =
                    await _context.Appointments.AnyAsync(a =>
                        a.PetId == petId &&
                        (a.Status == AppointmentStatus.Pending ||
                         a.Status == AppointmentStatus.Approved) &&
                        a.StartTime < endTime &&
                        a.EndTime > startTime);

                if (petOverlap)
                {
                    return new AppointmentResult(
                        false,
                        "Bu hayvanın aynı saatte başka bir randevusu var.");
                }

                var appointment = new Appointment
                {
                    PetId = petId,
                    VeterinarianId = veterinarianId,
                    ServiceId = serviceId,
                    StartTime = startTime,
                    EndTime = endTime,
                    DurationMinutes = service.DurationMinutes,
                    Price = service.Price,
                    Status = AppointmentStatus.Pending,
                    OwnerNotes = ownerNotes?.Trim(),
                    CreatedAt = DateTime.UtcNow
                };

                _context.Appointments.Add(appointment);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return new AppointmentResult(
                    true, null, appointment.Id);
            }
            catch (SqlException ex) when (ex.Number == 1205)
            {
                return new AppointmentResult(
                    false,
                    "Eşzamanlı randevu isteği oluştu. Tekrar deneyiniz.");
            }
            catch (DbUpdateException)
            {
                return new AppointmentResult(
                    false,
                    "Randevu kaydedilemedi. Lütfen tekrar deneyiniz.");
            }
        }
    }
}
