
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetCare.ViewModels
{
    public class AppointmentFormViewModel
    {
        [Range(1, int.MaxValue)]
        [Display(Name = "Evcil Hayvan")]
        public int PetId { get; set; }

        [Range(1, int.MaxValue)]
        [Display(Name = "Hizmet")]
        public int ServiceId { get; set; }

        [Range(1, int.MaxValue)]
        [Display(Name = "Veteriner Hekim")]
        public int VeterinarianId { get; set; }

        [Required(ErrorMessage = "Tarih seçiniz.")]
        [Display(Name = "Randevu Tarihi")]
        public DateOnly? Date { get; set; }
            = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

        [Required(ErrorMessage = "Randevu saati seçiniz.")]
        [Display(Name = "Randevu Saati")]
        public DateTime? StartTime { get; set; }

        [StringLength(500)]
        [Display(Name = "Randevu Notu")]
        public string? OwnerNotes { get; set; }

        [BindNever]
        public List<SelectListItem> Pets { get; set; }
            = new();

        [BindNever]
        public List<SelectListItem> Services { get; set; }
            = new();

        [BindNever]
        public List<SelectListItem> Veterinarians { get; set; }
            = new();
    }
}
