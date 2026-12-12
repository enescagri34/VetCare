using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace VetCare.ViewModels
{
    public class VeterinarianAssignmentsViewModel
    {
        [BindNever]
        public int VeterinarianId { get; set; }

        [BindNever]
        public string VeterinarianName { get; set; }
            = string.Empty;

        [BindNever]
        public string? Title { get; set; }

        public List<int> SelectedServiceIds { get; set; }
            = new();

        public List<int> SelectedSpecializationIds { get; set; }
            = new();

        [BindNever]
        public List<AssignmentOption> Services { get; set; }
            = new();

        [BindNever]
        public List<AssignmentOption> Specializations { get; set; }
            = new();
    }

    public class AssignmentOption
    {
        public int Id { get; set; }

        public string Name { get; set; }
            = string.Empty;

        public bool IsActive { get; set; } = true;
    }
}
