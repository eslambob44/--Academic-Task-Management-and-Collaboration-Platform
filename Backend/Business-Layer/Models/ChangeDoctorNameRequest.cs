using System.ComponentModel.DataAnnotations;

namespace Business_Layer.Models;

public class ChangeDoctorNameRequest
{
    [Required(ErrorMessage = "User name is required.")]
    [StringLength(256, ErrorMessage = "User name must not exceed 256 characters.")]
    public string UserName { get; set; } = string.Empty;
}