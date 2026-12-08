namespace VetCare.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }

        public int TotalVeterinarians { get; set; }

        public int TotalPets { get; set; }

        public int TotalServices { get; set; }

        public int TotalAppointments { get; set; }

        public int PendingAppointments { get; set; }

        public int ApprovedAppointments { get; set; }

        public int CompletedAppointments { get; set; }

        public int RejectedAppointments { get; set; }

        public int TotalVaccinations { get; set; }

        public decimal TotalRevenue { get; set; }
    }
}