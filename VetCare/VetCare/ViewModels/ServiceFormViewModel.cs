
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace VetCare.ViewModels
{
    public class ServiceFormViewModel
    {
        [BindNever]
        public int Id { get; set; }

        [Required(ErrorMessage = "Hizmet adı zorunludur.")]
        [StringLength(100)]
        [Display(Name = "Hizmet Adı")]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        [Display(Name = "Açıklama")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Hizmet süresi zorunludur.")]
        [Range(5, 480,
            ErrorMessage = "Hizmet süresi 5-480 dakika arasında olmalıdır.")]
        [Display(Name = "Süre (Dakika)")]
        public int? DurationMinutes { get; set; } = 30;

        [Required(ErrorMessage = "Hizmet ücreti zorunludur.")]
        [RegularExpression(@"^[0-9]{1,7}([.,][0-9]{1,2})?$",
            ErrorMessage = "Geçerli bir ücret giriniz.")]
        [Display(Name = "Ücret (TL)")]
        public string Price { get; set; } = "0";

        [Display(Name = "Hizmet Aktif")]
        public bool IsActive { get; set; } = true;
    }
}
