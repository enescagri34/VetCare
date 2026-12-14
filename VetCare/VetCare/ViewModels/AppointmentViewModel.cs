using VetCare.Models;

namespace VetCare.ViewModels
{
    public record AppointmentViewModel(
        Appointment Appointment,
        IReadOnlyList<AppointmentStatus> AllowedTransitions,
        bool HasExamination,
        ExaminationRecord? Examination = null)
    {
        public (string Text, string Css) Badge => StatusBadge(Appointment.Status);

        public static (string Text, string Css) StatusBadge(AppointmentStatus status) => status switch
        {
            AppointmentStatus.Pending => ("Onay bekliyor", "bg-warning text-dark"),
            AppointmentStatus.Approved => ("Onaylandı", "bg-primary"),
            AppointmentStatus.Rejected => ("Reddedildi", "bg-danger"),
            AppointmentStatus.Completed => ("Tamamlandı", "bg-success"),
            AppointmentStatus.Cancelled => ("İptal edildi", "bg-secondary"),
            _ => ("Bilinmiyor", "bg-secondary")
        };
    }
}
