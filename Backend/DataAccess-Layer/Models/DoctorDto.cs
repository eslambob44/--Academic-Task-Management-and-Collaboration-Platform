namespace DataAccess_Layer.Models;

public class DoctorDto : IProfileDto
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
