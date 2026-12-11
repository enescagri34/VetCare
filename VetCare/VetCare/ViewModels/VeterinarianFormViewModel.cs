
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace VetCare.ViewModels
{
    public class VeterinarianFormViewModel
    {
        [BindNever]
        public int Id { get; set; }

        [Required(ErrorMessage = "Ad zorunludur.")]
        [StringLength(50)]
        [Display(Name = "Ad")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Soyad zorunludur.")]
        [StringLength(50)]
        [Display(Name = "Soyad")]
        public string LastName { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")]
        [StringLength(256)]
        [Display(Name = "E-posta")]
        public string? Email { get; set; }

        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8)]
        [Display(Name = "Şifre")]
        public string? Password { get; set; }

        [Phone]
        [StringLength(20)]
        [Display(Name = "Telefon")]
        public string? PhoneNumber { get; set; }

        [StringLength(100)]
        [Display(Name = "Unvan")]
        public string? Title { get; set; }

        [StringLength(1000)]
        [Display(Name = "Özgeçmiş")]
        public string? Biography { get; set; }

        [Display(Name = "Veteriner Aktif")]
        public bool IsActive { get; set; } = true;
    }
}
