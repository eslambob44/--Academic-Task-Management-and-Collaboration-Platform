using System.ComponentModel.DataAnnotations;

namespace Business_Layer.Models
{
    public class SubjectRequest
    {
        [Required(ErrorMessage = "Subject name is required.")]
        [StringLength(100, ErrorMessage = "Subject name must not exceed 100 characters.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "At least one department is required.")]
        [MinLength(1, ErrorMessage = "At least one department is required.")]
        public List<long> DepartmentIds { get; set; } = new();

        public bool IsOpen { get; set; } = false;
    }
}
