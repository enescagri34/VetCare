
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetCare.ViewModels
{
    public class VaccinationFormViewModel
    {
        [BindNever]
        public int Id { get; set; }

        [Range(1, int.MaxValue,
            ErrorMessage = "Hayvan seçiniz.")]
        [Display(Name = "Evcil Hayvan")]
        public int PetId { get; set; }

        [Range(1, int.MaxValue,
            ErrorMessage = "Veteriner seçiniz.")]
        [Display(Name = "Veteriner Hekim")]
        public int VeterinarianId { get; set; }

        [Required(ErrorMessage = "Aşı adı zorunludur.")]
        [StringLength(100)]
        [Display(Name = "Aşı Adı")]
        public string VaccineName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Aşı tarihi zorunludur.")]
        [DataType(DataType.Date)]
        [Display(Name = "Aşı Tarihi")]
        public DateOnly? VaccinationDate { get; set; }
            = DateOnly.FromDateTime(DateTime.Today);

        [DataType(DataType.Date)]
        [Display(Name = "Sonraki Doz Tarihi")]
        public DateOnly? NextDoseDate { get; set; }

        [StringLength(500)]
        [Display(Name = "Notlar")]
        public string? Notes { get; set; }

        [BindNever]
        public string? PetName { get; set; }

        [BindNever]
        public string? VeterinarianName { get; set; }

        [BindNever]
        public List<SelectListItem> Pets { get; set; }
            = new();

        [BindNever]
        public List<SelectListItem> Veterinarians { get; set; }
            = new();
    }
}
