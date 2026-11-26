using System.ComponentModel.DataAnnotations;

namespace Business_Layer.Models
{
    public class ChangePasswordRequest
    {
        [Required(ErrorMessage = "Current password is required.")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required.")]
        [MinLength(10, ErrorMessage = "New password must be at least 10 characters.")]
        public string NewPassword { get; set; } = string.Empty;
    }
}
