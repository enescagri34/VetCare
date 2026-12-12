using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetCare.ViewModels
{
    public class PetFormViewModel
    {
        [BindNever]
        public int Id { get; set; }

        [Required(ErrorMessage = "Hayvan adı zorunludur.")]
        [StringLength(50)]
        [Display(Name = "Hayvan Adı")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Hayvan türü zorunludur.")]
        [StringLength(50)]
        [Display(Name = "Tür")]
        public string Species { get; set; } = string.Empty;

        [Required(ErrorMessage = "Irk bilgisi zorunludur.")]
        [StringLength(100)]
        [Display(Name = "Irk")]
        public string Breed { get; set; } = string.Empty;

        [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
        [DataType(DataType.Date)]
        [Display(Name = "Doğum Tarihi")]
        public DateOnly? BirthDate { get; set; }

        [Required(ErrorMessage = "Ağırlık zorunludur.")]
        [RegularExpression(@"^[0-9]{1,4}([.,][0-9]{1,2})?$",
            ErrorMessage = "Geçerli bir ağırlık giriniz.")]
        [Display(Name = "Ağırlık (kg)")]
        public string Weight { get; set; } = string.Empty;

        [StringLength(20)]
        [Display(Name = "Cinsiyet")]
        public string? Gender { get; set; }

        [StringLength(500)]
        [Url(ErrorMessage = "Geçerli bir URL giriniz.")]
        [Display(Name = "Fotoğraf Bağlantısı")]
        public string? PhotoUrl { get; set; }

        [Display(Name = "Hayvan Sahibi")]
        public string? OwnerId { get; set; }

        [BindNever]
        public List<SelectListItem> Owners { get; set; }
            = new();
    }
}
