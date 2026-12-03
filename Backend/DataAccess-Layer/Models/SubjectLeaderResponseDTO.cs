namespace DataAccess_Layer.Models;

public class SubjectLeaderResponseDTO
{
    public long Id { get; set; }
    public long EnrolledSubjectId { get; set; }
    public long StudentId { get; set; }
    public string StudentCardId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long EnrollmentId { get; set; }
    public bool IsAccepted { get; set; }
    public long DoctorAcceptedId { get; set; }
}
