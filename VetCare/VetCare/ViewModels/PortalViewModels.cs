using VetCare.Models;

namespace VetCare.ViewModels;

public record DoctorCard(string Name, string? Title, List<string> Specialties);
public record HomeViewModel(Clinic? Clinic, List<Service> Services, List<DoctorCard> Doctors,
    List<ClinicWorkingHour> Hours);

public class VisitRow
{
    public int Id { get; init; }
    public required string Pet { get; init; }
    public required string Service { get; init; }
    public DateTime Start { get; init; }
    public AppointmentStatus Status { get; init; }
    public bool Examined { get; init; }
    public DateTime LastChange { get; init; }
}
public record CareRow(int PetId, string Name, string Description, DateOnly? Date);
public record WorkWindow(DateOnly Date, TimeOnly Start, TimeOnly End);
public record DashboardViewModel(string Name, bool IsVet, List<Pet> Pets, List<VisitRow> Today,
    List<VisitRow> Upcoming, List<VisitRow> Pending, List<VisitRow> Completed, List<WorkWindow> Windows,
    List<CareRow> Doses, List<CareRow> Checks);
public record ServiceCount(string Name, int Count);
public record AdminOverview(int Users, int Doctors, int Pets, int Services, int Vaccines, int Exams,
    decimal CompletedValue, Dictionary<AppointmentStatus, int> Counts, List<VisitRow> Upcoming,
    List<VisitRow> Pending, List<VisitRow> Latest, List<ServiceCount> Popular);
