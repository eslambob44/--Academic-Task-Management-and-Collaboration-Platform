namespace DataAccess_Layer.Models;

public class StudentEnrolledSubjectResponseDTO
{
    public long EnrolledSubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public List<string> DoctorNames { get; set; } = new();
    public List<string> TaNames { get; set; } = new();
    public List<string> DepartmentNames { get; set; } = new();
    public string Status { get; set; } = string.Empty;
}