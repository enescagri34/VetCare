using VetCare.Models;

namespace VetCare.ViewModels;

public record PetHistoryViewModel(int PetId, string Name, string Species,
    List<PetVaccination> Vaccinations, List<ExaminationVisit> Examinations,
    List<PetAppointment> Appointments, List<PlannedCare> Upcoming);

public record PetVaccination(string Name, DateOnly Date, DateOnly? NextDoseDate,
    string Veterinarian, string? Notes);

public record PetAppointment(int Id, DateTime StartTime, string Service,
    string Veterinarian, AppointmentStatus Status);

public record PlannedCare(DateOnly Date, string Description);
