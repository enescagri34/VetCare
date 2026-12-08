
namespace VetCare.ViewModels
{
    public class ClinicWorkingHoursViewModel
    {
        public List<ClinicWorkingHourInput> Hours { get; set; }
            = new();
    }

    public class ClinicWorkingHourInput
    {
        public TimeOnly? OpeningTime { get; set; }

        public TimeOnly? ClosingTime { get; set; }

        public bool IsClosed { get; set; }
    }
}
