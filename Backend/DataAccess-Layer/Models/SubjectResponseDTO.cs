namespace DataAccess_Layer.Models;

public class SubjectResponseDTO : SubjectDto
{
    public List<string> DepartmentNames { get; set; } = new();
    public SubjectStatus Status { get; set; }
}
