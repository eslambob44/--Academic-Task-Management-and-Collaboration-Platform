using System.ComponentModel.DataAnnotations;

namespace Business_Layer.Models
{
    public class ResendConfirmationRequest
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Email is not a valid address.")]
        [StringLength(256, ErrorMessage = "Email must not exceed 256 characters.")]
        public string Email { get; set; } = string.Empty;
    }
}
