using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetCare.Models;

namespace VetCare.ViewModels;

public record ExaminationVisit(int AppointmentId, int PetId, string PetName,
    string OwnerName, string VeterinarianName, string ServiceName,
    DateTime StartTime, ExaminationRecord? Record);

public class ExaminationFormViewModel
{
    [BindNever, ValidateNever]
    public ExaminationVisit Visit { get; set; } = null!;

    [Display(Name = "Bulgular")]
    [Required(ErrorMessage = "Muayene bulgularını yazınız.")]
    [StringLength(2000, ErrorMessage = "Bulgular en fazla 2000 karakter olabilir.")]
    public string Findings { get; set; } = string.Empty;

    [Display(Name = "Tanı")]
    [StringLength(1000, ErrorMessage = "Tanı en fazla 1000 karakter olabilir.")]
    public string? Diagnosis { get; set; }

    [Display(Name = "Tedavi")]
    [StringLength(2000, ErrorMessage = "Tedavi en fazla 2000 karakter olabilir.")]
    public string? Treatment { get; set; }

    [Display(Name = "Öneriler")]
    [StringLength(1000, ErrorMessage = "Öneriler en fazla 1000 karakter olabilir.")]
    public string? Recommendations { get; set; }

    [Display(Name = "Kontrol tarihi"), DataType(DataType.Date)]
    public DateOnly? FollowUpDate { get; set; }
}
