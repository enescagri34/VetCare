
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

        public static bool IsBookingDate(DateOnly date)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            return date >= today && date <= today.AddDays(90);
        }

        public Task<BookingInfo?> GetBookingInfoAsync(int serviceId, int veterinarianId, CancellationToken ct) =>
            _context.VeterinarianServices.AsNoTracking()
                .Where(x => x.ServiceId == serviceId && x.VeterinarianId == veterinarianId &&
                    x.Service.IsActive && x.Service.Clinic.IsActive && x.Veterinarian.IsActive &&
                    x.Service.ClinicId == x.Veterinarian.ClinicId)
                .Select(x => new BookingInfo(x.Service.Name,
                    x.Veterinarian.User.FirstName + " " + x.Veterinarian.User.LastName,
                    x.Service.DurationMinutes, x.Service.Price)).SingleOrDefaultAsync(ct);

        public Task<List<AppointmentSlot>> GetAvailableSlotsAsync(
            int serviceId, int veterinarianId, DateOnly date, CancellationToken ct = default) =>
            FindSlotsAsync(serviceId, _context.Veterinarians.Where(v => v.Id == veterinarianId),
                date, ct);

        // Listeyi sayfalamadan önce tüm adayları üç toplu sorguyla değerlendir.
        public async Task<int[]> GetBookableVeterinarianIdsAsync(
            IQueryable<Veterinarian> candidates, int? serviceId, DateOnly date, CancellationToken ct)
        {
            var slots = await FindSlotsAsync(serviceId, candidates, date, ct, firstPerVet: true);
            return slots.Select(s => s.VeterinarianId).ToArray();
        }

        private async Task<List<AppointmentSlot>> FindSlotsAsync(
            int? serviceId, IQueryable<Veterinarian> candidates, DateOnly date, CancellationToken ct,
            int? petId = null, Appointment? pending = null, bool firstPerVet = false, int? editingId = null)
        {
            if (!IsBookingDate(date))
                return [];

            var day = date.DayOfWeek;
            var schedules = await (
                from vet in candidates.AsNoTracking()
                join link in _context.VeterinarianServices on vet.Id equals link.VeterinarianId
                join hours in _context.ClinicWorkingHours on vet.ClinicId equals hours.ClinicId
                where vet.IsActive && vet.Clinic.IsActive && link.Service.IsActive &&
                    link.Service.ClinicId == vet.ClinicId && (!serviceId.HasValue || link.ServiceId == serviceId) &&
                    link.Service.DurationMinutes >= 5 && link.Service.DurationMinutes <= 480 &&
                    hours.DayOfWeek == day && !hours.IsClosed &&
                    _context.VeterinarianAvailabilities.Any(a => a.VeterinarianId == vet.Id &&
                        a.Date == date && a.IsAvailable)
                select new { vet.Id, link.Service.DurationMinutes, hours.OpeningTime, hours.ClosingTime }
            ).ToListAsync(ct);
            if (schedules.Count == 0)
                return [];

            var ids = schedules.Select(s => s.Id).Distinct().ToArray();
            var windows = (await _context.VeterinarianAvailabilities.AsNoTracking()
                .Where(a => ids.Contains(a.VeterinarianId) && a.Date == date && a.IsAvailable)
                .Select(a => new { a.VeterinarianId, a.StartTime, a.EndTime })
                .ToListAsync(ct)).ToLookup(a => a.VeterinarianId);

            var dayStart = date.ToDateTime(TimeOnly.MinValue);
            var dayEnd = dayStart.AddDays(1);
            var excludedId = editingId ?? pending?.Id;
            var bookings = await _context.Appointments.AsNoTracking()
                .Where(a => a.Id != excludedId &&
                    (ids.Contains(a.VeterinarianId) || a.PetId == petId) &&
                    (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved) &&
                    a.StartTime < dayEnd && a.EndTime > dayStart)
                .Select(a => new { a.VeterinarianId, a.PetId, a.StartTime, a.EndTime })
                .ToListAsync(ct);
            var byVet = bookings.ToLookup(a => a.VeterinarianId);
            var byPet = bookings.Where(a => a.PetId == petId).ToArray();

            var slots = new List<AppointmentSlot>();
            var matched = new HashSet<int>();
            var now = DateTime.Now;
            foreach (var schedule in schedules)
            {
                ct.ThrowIfCancellationRequested();
                if (matched.Contains(schedule.Id))
                    continue;
                var duration = schedule.DurationMinutes;
                if (pending != null && (pending.DurationMinutes != duration ||
                    pending.EndTime != pending.StartTime.AddMinutes(duration)))
                    continue;

                var closing = date.ToDateTime(schedule.ClosingTime);
                for (var start = date.ToDateTime(schedule.OpeningTime);
                     start.AddMinutes(duration) <= closing; start = start.AddMinutes(15))
                {
                    var end = start.AddMinutes(duration);
                    if (start <= now || !windows[schedule.Id].Any(w =>
                        date.ToDateTime(w.StartTime) <= start && date.ToDateTime(w.EndTime) >= end))
                        continue;
                    if (byVet[schedule.Id].Any(a => a.StartTime < end && a.EndTime > start) ||
                        byPet.Any(a => a.StartTime < end && a.EndTime > start))
                        continue;

                    slots.Add(new(schedule.Id, start, end));
                    if (firstPerVet)
                    {
                        matched.Add(schedule.Id);
                        break;
                    }
                }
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
            string? rejectionReason = null,
            CancellationToken ct = default)
        {
            var conflict = new AppointmentResult(false,
                "Randevuya erişilemiyor veya durumu değişti. Listeyi yenileyiniz.", Code: AppointmentError.ConcurrentChange);

            string? reason = target == AppointmentStatus.Rejected ? rejectionReason?.Trim() : null;
            if (target == AppointmentStatus.Rejected &&
                (string.IsNullOrWhiteSpace(reason) || reason.Length > 500))
                return new(false, "Ret nedeni 1 ile 500 karakter arasında olmalıdır.", Code: AppointmentError.InvalidInput);

            try
            {
                await using var transaction = await _context.Database
                    .BeginTransactionAsync(IsolationLevel.Serializable, ct);

                // Eski bir form, sonradan onaylanan randevuyu iptal edemez.
                var scoped = AccessibleAppointments(user).Where(a => a.Id == id);
                var appointment = await scoped.SingleOrDefaultAsync(ct);
                if (appointment == null)
                    return new(false, "Randevu bulunamadı.", Code: AppointmentError.NotFound);

                var query = scoped.Where(a => a.Status == expectedStatus);
                if (appointment.Status != expectedStatus)
                    return conflict;

                if (!AllowedTransitions(user, appointment, DateTime.Now).Contains(target))
                    return new(false, "Bu randevu için seçilen işlem yapılamaz.", Code: AppointmentError.InvalidTransition);

                if (target == AppointmentStatus.Approved)
                {
                    var slots = await FindSlotsAsync(
                        appointment.ServiceId, _context.Veterinarians.Where(v => v.Id == appointment.VeterinarianId),
                        DateOnly.FromDateTime(appointment.StartTime), ct, appointment.PetId, appointment);

                    if (!slots.Any(s => s.StartTime == appointment.StartTime))
                        return new(false, "Randevu artık uygun değil. Hizmeti ve takvimi kontrol ediniz.", Code: AppointmentError.SlotUnavailable);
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
                    .SetProperty(a => a.UpdatedAt, updatedAt), ct);

                if (changed != 1)
                    return conflict;

                await transaction.CommitAsync(ct);
                return new(true, AppointmentId: id);
            }
            catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
            {
                return conflict;
            }
        }

        public static bool CanEdit(Appointment a) =>
            a.StartTime > DateTime.Now && a.Status is AppointmentStatus.Pending or AppointmentStatus.Approved;

        public static long Version(Appointment a) => (a.UpdatedAt ?? a.CreatedAt).Ticks;

        public async Task<List<AppointmentSlot>?> EditSlotsAsync(ClaimsPrincipal user, int id,
            int serviceId, int veterinarianId, DateOnly date, CancellationToken ct)
        {
            var item = await AccessibleAppointments(user).SingleOrDefaultAsync(a => a.Id == id, ct);
            if (item == null || !CanEdit(item) ||
                !(user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Member))) return null;
            return await FindSlotsAsync(serviceId, _context.Veterinarians.Where(v => v.Id == veterinarianId),
                date, ct, item.PetId, editingId: id);
        }

        public async Task<AppointmentResult> DeleteAsync(ClaimsPrincipal user, int id, CancellationToken ct)
        {
            if (!user.IsInRole(RoleNames.Admin))
                return new(false, "Yetkisiz işlem.", Code: AppointmentError.Forbidden);

            // Durum, muayene bağlantısı ve silme tek SQL işleminde denetlenir.
            try
            {
                var removed = await AccessibleAppointments(user)
                    .Where(a => a.Id == id && (a.Status == AppointmentStatus.Cancelled ||
                        a.Status == AppointmentStatus.Rejected) &&
                        !_context.ExaminationRecords.Any(e => e.AppointmentId == a.Id))
                    .ExecuteDeleteAsync(ct);
                if (removed == 1) return new(true, AppointmentId: id);
            }
            catch (SqlException ex) when (ex.Number is 547 or 1205) { }
            return new(false, "Yalnızca muayenesiz, iptal edilmiş veya reddedilmiş kayıtlar silinebilir.",
                Code: AppointmentError.InvalidTransition);
        }

        public Task<AppointmentResult> EditAsync(ClaimsPrincipal user, int id, long version, int petId,
            int veterinarianId, int serviceId, DateTime startTime, string? notes, CancellationToken ct = default) =>
            SaveAsync(user, petId, veterinarianId, serviceId, startTime, notes, id, version, ct);

        public Task<AppointmentResult> CreateAsync(ClaimsPrincipal user, int petId, int veterinarianId,
            int serviceId, DateTime startTime, string? ownerNotes, CancellationToken ct = default) =>
            SaveAsync(user, petId, veterinarianId, serviceId, startTime, ownerNotes, null, 0, ct);

        private async Task<AppointmentResult> SaveAsync(
            ClaimsPrincipal user,
            int petId,
            int veterinarianId,
            int serviceId,
            DateTime startTime,
            string? ownerNotes, int? editingId, long version,
            CancellationToken ct)
        {
            var currentUserId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var isAdmin = user.IsInRole(RoleNames.Admin);
            if (user.Identity?.IsAuthenticated != true ||
                string.IsNullOrWhiteSpace(currentUserId) ||
                (!isAdmin && !user.IsInRole(RoleNames.Member)))
            {
                return new AppointmentResult(
                    false, "Geçerli kullanıcı bulunamadı.", Code: AppointmentError.Forbidden);
            }

            if (ownerNotes?.Length > 500)
            {
                return new AppointmentResult(
                    false, "Notlar en fazla 500 karakter olabilir.", Code: AppointmentError.InvalidInput);
            }

            // Saatler kliniğin yerel saati olarak saklanır.
            if (startTime.Kind == DateTimeKind.Utc)
            {
                return new AppointmentResult(
                    false, "Klinik yerel saatini kullanınız.", Code: AppointmentError.InvalidInput);
            }

            try
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable, ct);

                Appointment? original = null;
                if (editingId.HasValue)
                {
                    original = await AccessibleAppointments(user).AsTracking()
                        .SingleOrDefaultAsync(a => a.Id == editingId, ct);
                    if (original == null || original.PetId != petId)
                        return new(false, "Randevu bulunamadı.", Code: AppointmentError.NotFound);
                    if (!CanEdit(original) || Version(original) != version ||
                        await _context.ExaminationRecords.AnyAsync(e => e.AppointmentId == original.Id, ct))
                        return new(false, "Kayıt değişti veya düzenlemeye kapandı. Sayfayı yenileyin.",
                            Code: AppointmentError.ConcurrentChange);
                }

                // Hayvan sahipliği kontrolü
                bool validPet = await _context.Pets.AnyAsync(p =>
                    p.Id == petId &&
                    (isAdmin || p.OwnerId == currentUserId), ct);

                if (!validPet)
                {
                    return new AppointmentResult(
                        false, "Geçerli bir evcil hayvan seçiniz.", Code: AppointmentError.NotFound);
                }

                var service = await _context.Services
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s =>
                        s.Id == serviceId && s.IsActive && s.Clinic.IsActive, ct);

                if (service == null)
                {
                    return new AppointmentResult(
                        false, "Hizmet bulunamadı.", Code: AppointmentError.NotFound);
                }

                var date = DateOnly.FromDateTime(startTime);

                // Tüm klinik, hizmet, veteriner ve
                // müsaitlik kontrollerini tekrar gerçekleştir.
                var availableSlots =
                    await FindSlotsAsync(
                        serviceId, _context.Veterinarians.Where(v => v.Id == veterinarianId), date, ct, petId, editingId: editingId);

                if (!availableSlots.Any(s => s.StartTime == startTime))
                {
                    return new AppointmentResult(
                        false,
                        "Seçilen saat uygun değil veya artık dolu.", Code: AppointmentError.SlotUnavailable);
                }

                var endTime = startTime.AddMinutes(
                    service.DurationMinutes);

                var appointment = original ?? new Appointment { PetId = petId, CreatedAt = DateTime.UtcNow };
                var rescheduled = appointment.StartTime != startTime || appointment.ServiceId != serviceId ||
                    appointment.VeterinarianId != veterinarianId || appointment.Price != service.Price ||
                    appointment.DurationMinutes != service.DurationMinutes;

                appointment.VeterinarianId = veterinarianId;
                appointment.ServiceId = serviceId;
                appointment.StartTime = startTime;
                appointment.EndTime = endTime;
                appointment.DurationMinutes = service.DurationMinutes;
                appointment.Price = service.Price;
                appointment.OwnerNotes = ownerNotes?.Trim();
                if (rescheduled) appointment.Status = AppointmentStatus.Pending;

                if (original == null)
                    _context.Appointments.Add(appointment);
                else
                    appointment.UpdatedAt = new DateTime(Math.Max(DateTime.UtcNow.Ticks, version + 1), DateTimeKind.Utc);

                await _context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                // Oluşturma yanıtı, sonradan yapılan durum değişikliklerinden etkilenmesin.
                return new AppointmentResult(true, AppointmentId: appointment.Id,
                    Created: new DTOs.AppointmentDetailDto(appointment.Id, petId, veterinarianId,
                        serviceId, startTime, endTime, appointment.DurationMinutes, appointment.Price,
                        appointment.Status.ToString(), appointment.OwnerNotes, appointment.RejectionReason,
                        appointment.CreatedAt, appointment.UpdatedAt));
            }
            catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
            {
                return new AppointmentResult(
                    false,
                    "Eşzamanlı randevu isteği oluştu. Tekrar deneyiniz.", Code: AppointmentError.ConcurrentChange);
            }
            catch (DbUpdateException)
            {
                return new AppointmentResult(
                    false,
                    "Randevu kaydedilemedi. Lütfen tekrar deneyiniz.", Code: AppointmentError.StorageFailure);
            }
        }
    }
}
