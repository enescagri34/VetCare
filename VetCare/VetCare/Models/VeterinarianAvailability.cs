using System.ComponentModel.DataAnnotations;

namespace VetCare.Models
{
    public class VeterinarianAvailability
    {
        public int Id { get; set; }

        public int VeterinarianId { get; set; }

        public Veterinarian Veterinarian { get; set; } = null!;

        [Required]
        public DateOnly Date { get; set; }

        [Required]
        public TimeOnly StartTime { get; set; }

        [Required]
        public TimeOnly EndTime { get; set; }

        public bool IsAvailable { get; set; } = true;
    }
}