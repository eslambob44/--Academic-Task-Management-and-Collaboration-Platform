namespace DataAccess_Layer.Models;

public class StudentDto : IProfileDto
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string StudentCardId { get; set; } = string.Empty;
    public long DepartmentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsDeleted { get; set; } = false;
}
