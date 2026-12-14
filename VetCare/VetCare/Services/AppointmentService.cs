
using System.Data;
using System.Security.Claims;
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

        // Takvim değişikliği ve kaydetme aynı Serializable işlemde yapılır.
        public static IQueryable<Appointment> ActiveReservations(ApplicationDbContext context) =>
            context.Appointments.AsNoTracking().Where(a =>
                (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved) &&
                a.EndTime > DateTime.Now);

        public IQueryable<Appointment> AccessibleAppointments(ClaimsPrincipal user)
        {
            var query = _context.Appointments.AsNoTracking();
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);

            if (user.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(userId))
                return query.Where(a => false);

            if (user.IsInRole(RoleNames.Admin))
                return query;

            if (user.IsInRole(RoleNames.Veterinarian))
                return query.Where(a => a.Veterinarian.IsActive &&
                                        a.Veterinarian.UserId == userId);

            return user.IsInRole(RoleNames.Member)
                ? query.Where(a => a.Pet.OwnerId == userId)
                : query.Where(a => false);
        }

        public Task<List<DateTime>> GetAvailableSlotsAsync(
            int serviceId,
            int veterinarianId,
            DateOnly date) =>
            FindSlotsAsync(serviceId, veterinarianId, date);

        // Oluşturma ve onayda hayvanın diğer hekimlerdeki saatlerini de denetle.
        private async Task<List<DateTime>> FindSlotsAsync(
            int serviceId,
            int veterinarianId,
            DateOnly date,
            int? petId = null,
            Appointment? pending = null)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);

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

            if (pending != null &&
                (pending.DurationMinutes != service.DurationMinutes ||
                 pending.EndTime != pending.StartTime.AddMinutes(service.DurationMinutes)))
                return [];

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

            var excludedId = pending?.Id;
            var appointments = await _context.Appointments
                .AsNoTracking()
                .Where(a =>
                    a.Id != excludedId &&
                    (a.VeterinarianId == veterinarianId || a.PetId == petId) &&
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
            var now = DateTime.Now;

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

        // Yalnızca AccessibleAppointments ile kapsamı belirlenmiş kayıtlar için.
        public static IReadOnlyList<AppointmentStatus> AllowedTransitions(
            ClaimsPrincipal user, Appointment appointment, DateTime now)
        {
            var staff = user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Veterinarian);
            var upcoming = appointment.StartTime > now;

            return appointment.Status switch
            {
                AppointmentStatus.Pending when staff && upcoming =>
                    [AppointmentStatus.Approved, AppointmentStatus.Rejected, AppointmentStatus.Cancelled],
                AppointmentStatus.Pending when staff =>
                    [AppointmentStatus.Rejected, AppointmentStatus.Cancelled],
                AppointmentStatus.Approved when staff && !upcoming =>
                    [AppointmentStatus.Completed, AppointmentStatus.Cancelled],
                AppointmentStatus.Pending or AppointmentStatus.Approved
                    when upcoming && (staff || user.IsInRole(RoleNames.Member)) =>
                    [AppointmentStatus.Cancelled],
                _ => []
            };
        }

        public async Task<AppointmentResult> ChangeStatusAsync(
            ClaimsPrincipal user,
            int id,
            AppointmentStatus expectedStatus,
            AppointmentStatus target,
            string? rejectionReason = null)
        {
            var conflict = new AppointmentResult(false,
                "Randevuya erişilemiyor veya durumu değişti. Listeyi yenileyiniz.");

            string? reason = target == AppointmentStatus.Rejected ? rejectionReason?.Trim() : null;
            if (target == AppointmentStatus.Rejected &&
                (string.IsNullOrWhiteSpace(reason) || reason.Length > 500))
                return new(false, "Ret nedeni 1 ile 500 karakter arasında olmalıdır.");

            try
            {
                await using var transaction = await _context.Database
                    .BeginTransactionAsync(IsolationLevel.Serializable);

                // Eski bir form, sonradan onaylanan randevuyu iptal edemez.
                var query = AccessibleAppointments(user)
                    .Where(a => a.Id == id && a.Status == expectedStatus);
                var appointment = await query.SingleOrDefaultAsync();
                if (appointment == null)
                    return conflict;

                if (!AllowedTransitions(user, appointment, DateTime.Now).Contains(target))
                    return new(false, "Bu randevu için seçilen işlem yapılamaz.");

                if (target == AppointmentStatus.Approved)
                {
                    var slots = await FindSlotsAsync(
                        appointment.ServiceId, appointment.VeterinarianId,
                        DateOnly.FromDateTime(appointment.StartTime),
                        appointment.PetId, appointment);

                    if (!slots.Contains(appointment.StartTime))
                        return new(false, "Randevu artık uygun değil. Hizmeti ve takvimi kontrol ediniz.");
                }

                // Kilit beklerken başlangıç saati geçmiş olabilir.
                if (target == AppointmentStatus.Approved ||
                    (target == AppointmentStatus.Cancelled &&
                     !user.IsInRole(RoleNames.Admin) && !user.IsInRole(RoleNames.Veterinarian)))
                    query = query.Where(a => a.StartTime > DateTime.Now);

                var updatedAt = DateTime.UtcNow;
                var changed = await query.ExecuteUpdateAsync(setters => setters
                    .SetProperty(a => a.Status, target)
                    .SetProperty(a => a.RejectionReason, reason)
                    .SetProperty(a => a.UpdatedAt, updatedAt));

                if (changed != 1)
                    return conflict;

                await transaction.CommitAsync();
                return new(true, AppointmentId: id);
            }
            catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
            {
                return conflict;
            }
        }

        // Randevu oluştur
        public async Task<AppointmentResult> CreateAsync(
            ClaimsPrincipal user,
            int petId,
            int veterinarianId,
            int serviceId,
            DateTime startTime,
            string? ownerNotes)
        {
            var currentUserId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var isAdmin = user.IsInRole(RoleNames.Admin);
            if (user.Identity?.IsAuthenticated != true ||
                string.IsNullOrWhiteSpace(currentUserId) ||
                (!isAdmin && !user.IsInRole(RoleNames.Member)))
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
                    await FindSlotsAsync(
                        serviceId, veterinarianId, date, petId);

                if (!availableSlots.Contains(startTime))
                {
                    return new AppointmentResult(
                        false,
                        "Seçilen saat uygun değil veya artık dolu.");
                }

                var endTime = startTime.AddMinutes(
                    service.DurationMinutes);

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
            catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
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
