using System.ComponentModel.DataAnnotations;

namespace VetCare.Models
{
    public class ExaminationRecord
    {
        public int Id { get; set; }

        public int AppointmentId { get; set; }

        public Appointment Appointment { get; set; } = null!;

        [Required]
        [StringLength(2000)]
        public string Findings { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Diagnosis { get; set; }

        [StringLength(2000)]
        public string? Treatment { get; set; }

        [StringLength(1000)]
        public string? Recommendations { get; set; }

        [DataType(DataType.Date)]
        public DateOnly? FollowUpDate { get; set; }

        public DateTime CreatedAt { get; set; }
            = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }
    }
}