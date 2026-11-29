namespace DataAccess_Layer.Models;

public class StudentSubjectRequestDto
{
    public long EnrollmentId { get; set; }
    public long SubjectOwnerId { get; set; }
    public long SubjectId { get; set; }
    public long StudentId { get; set; }
    public string StudentCardId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}