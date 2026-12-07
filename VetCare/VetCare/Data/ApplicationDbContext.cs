
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetCare.Models;

namespace VetCare.Data
{
    public class ApplicationDbContext
        : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Veritabanı tabloları
        public DbSet<Clinic> Clinics { get; set; }
        public DbSet<ClinicWorkingHour> ClinicWorkingHours { get; set; }
        public DbSet<Service> Services { get; set; }
        public DbSet<Veterinarian> Veterinarians { get; set; }
        public DbSet<Specialization> Specializations { get; set; }
        public DbSet<VeterinarianSpecialization> VeterinarianSpecializations { get; set; }
        public DbSet<VeterinarianService> VeterinarianServices { get; set; }
        public DbSet<VeterinarianAvailability> VeterinarianAvailabilities { get; set; }
        public DbSet<Pet> Pets { get; set; }
        public DbSet<VaccinationRecord> VaccinationRecords { get; set; }
        public DbSet<Appointment> Appointments { get; set; }
        public DbSet<ExaminationRecord> ExaminationRecords { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Veteriner - Kullanıcı (One-to-One)
            builder.Entity<Veterinarian>()
                .HasOne(v => v.User)
                .WithOne()
                .HasForeignKey<Veterinarian>(v => v.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Veteriner - Klinik
            builder.Entity<Veterinarian>()
                .HasOne(v => v.Clinic)
                .WithMany()
                .HasForeignKey(v => v.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            // Hizmet - Klinik
            builder.Entity<Service>()
                .HasOne(s => s.Clinic)
                .WithMany()
                .HasForeignKey(s => s.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            // Klinik çalışma saatleri
            builder.Entity<ClinicWorkingHour>()
                .HasOne(c => c.Clinic)
                .WithMany()
                .HasForeignKey(c => c.ClinicId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ClinicWorkingHour>()
                .HasIndex(c => new { c.ClinicId, c.DayOfWeek })
                .IsUnique();

            // Veteriner - Uzmanlık (Composite Key)
            builder.Entity<VeterinarianSpecialization>()
                .HasKey(vs => new
                {
                    vs.VeterinarianId,
                    vs.SpecializationId
                });

            builder.Entity<VeterinarianSpecialization>()
                .HasOne(vs => vs.Veterinarian)
                .WithMany()
                .HasForeignKey(vs => vs.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<VeterinarianSpecialization>()
                .HasOne(vs => vs.Specialization)
                .WithMany()
                .HasForeignKey(vs => vs.SpecializationId)
                .OnDelete(DeleteBehavior.Cascade);

            // Veteriner - Hizmet (Composite Key)
            builder.Entity<VeterinarianService>()
                .HasKey(vs => new
                {
                    vs.VeterinarianId,
                    vs.ServiceId
                });

            builder.Entity<VeterinarianService>()
                .HasOne(vs => vs.Veterinarian)
                .WithMany()
                .HasForeignKey(vs => vs.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<VeterinarianService>()
                .HasOne(vs => vs.Service)
                .WithMany()
                .HasForeignKey(vs => vs.ServiceId)
                .OnDelete(DeleteBehavior.Cascade);

            // Veteriner müsaitlik saatleri
            builder.Entity<VeterinarianAvailability>()
                .HasOne(v => v.Veterinarian)
                .WithMany()
                .HasForeignKey(v => v.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<VeterinarianAvailability>()
                .HasIndex(v => new { v.VeterinarianId, v.Date });

            // Evcil hayvan - Sahip
            builder.Entity<Pet>()
                .HasOne(p => p.Owner)
                .WithMany()
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            // Aşı kaydı - Evcil hayvan
            builder.Entity<VaccinationRecord>()
                .HasOne(v => v.Pet)
                .WithMany()
                .HasForeignKey(v => v.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            // Aşı kaydı - Veteriner
            builder.Entity<VaccinationRecord>()
                .HasOne(v => v.Veterinarian)
                .WithMany()
                .HasForeignKey(v => v.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            // Randevu - Evcil hayvan
            builder.Entity<Appointment>()
                .HasOne(a => a.Pet)
                .WithMany()
                .HasForeignKey(a => a.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            // Randevu - Veteriner
            builder.Entity<Appointment>()
                .HasOne(a => a.Veterinarian)
                .WithMany()
                .HasForeignKey(a => a.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            // Randevu - Hizmet
            builder.Entity<Appointment>()
                .HasOne(a => a.Service)
                .WithMany()
                .HasForeignKey(a => a.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            // Randevu sorguları için indeks
            builder.Entity<Appointment>()
                .HasIndex(a => new
                {
                    a.VeterinarianId,
                    a.StartTime,
                    a.EndTime
                });

            // Randevu - Muayene kaydı (One-to-One)
            builder.Entity<ExaminationRecord>()
                .HasOne(e => e.Appointment)
                .WithOne()
                .HasForeignKey<ExaminationRecord>(
                    e => e.AppointmentId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
