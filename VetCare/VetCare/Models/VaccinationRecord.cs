using System.ComponentModel.DataAnnotations;

namespace VetCare.Models
{
    public class VaccinationRecord
    {
        public int Id { get; set; }

        public int PetId { get; set; }

        public Pet Pet { get; set; } = null!;

        public int VeterinarianId { get; set; }

        public Veterinarian Veterinarian { get; set; } = null!;

        [Required]
        [StringLength(100)]
        public string VaccineName { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Date)]
        public DateOnly VaccinationDate { get; set; }

        [DataType(DataType.Date)]
        public DateOnly? NextDoseDate { get; set; }

        [StringLength(1000)]
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}