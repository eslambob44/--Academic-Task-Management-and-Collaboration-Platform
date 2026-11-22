namespace DataAccess_Layer.Models;

public class DoctorResponseDTO : DoctorDto
{
    public string DepartmentName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
