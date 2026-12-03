using System.ComponentModel.DataAnnotations;

namespace Business_Layer.Models
{
    public class RegisterStudentRequest
    {
        [Required(ErrorMessage = "User name is required.")]
        [StringLength(256, ErrorMessage = "User name must not exceed 256 characters.")]
        public string UserName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Email is not a valid address.")]
        [StringLength(256, ErrorMessage = "Email must not exceed 256 characters.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Student card ID is required.")]
        [RegularExpression(@"^\d{9}$", ErrorMessage = "Student card ID must be exactly 9 digits.")]
        public string StudentCardId { get; set; } = string.Empty;

        [Required(ErrorMessage = "Department is required.")]
        [Range(1, long.MaxValue, ErrorMessage = "Department is required.")]
        public long DepartmentId { get; set; }
    }
}
