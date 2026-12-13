
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetCare.ViewModels
{
    public class AvailabilityFormViewModel
    {
        [BindNever]
        public int Id { get; set; }

        [Range(1, int.MaxValue,
            ErrorMessage = "Veteriner seçiniz.")]
        [Display(Name = "Veteriner")]
        public int VeterinarianId { get; set; }

        [Required(ErrorMessage = "Tarih zorunludur.")]
        [DataType(DataType.Date)]
        [Display(Name = "Tarih")]
        public DateOnly? Date { get; set; }
            = DateOnly.FromDateTime(DateTime.Today);

        [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
        [Display(Name = "Başlangıç Saati")]
        public TimeOnly? StartTime { get; set; }
            = new TimeOnly(9, 0);

        [Required(ErrorMessage = "Bitiş saati zorunludur.")]
        [Display(Name = "Bitiş Saati")]
        public TimeOnly? EndTime { get; set; }
            = new TimeOnly(18, 0);

        [Display(Name = "Müsait")]
        public bool IsAvailable { get; set; } = true;

        [BindNever]
        public List<SelectListItem> Veterinarians { get; set; }
            = new();
    }
}
