using System.ComponentModel.DataAnnotations;

namespace VetCare.Models
{
    public class Veterinarian
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        public ApplicationUser User { get; set; } = null!;

        public int ClinicId { get; set; }

        public Clinic Clinic { get; set; } = null!;

        [StringLength(100)]
        public string? Title { get; set; }

        [StringLength(1000)]
        public string? Biography { get; set; }

        public bool IsActive { get; set; } = true;
    }
}