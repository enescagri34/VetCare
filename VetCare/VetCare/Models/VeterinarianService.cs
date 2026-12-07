namespace VetCare.Models
{
    public class VeterinarianService
    {
        public int VeterinarianId { get; set; }

        public Veterinarian Veterinarian { get; set; } = null!;

        public int ServiceId { get; set; }

        public Service Service { get; set; } = null!;
    }
}