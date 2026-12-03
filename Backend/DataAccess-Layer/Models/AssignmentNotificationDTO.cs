using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Models;

public class AssignmentNotificationDTO
{
    public long AssignmentId { get; set; }
    public long EnrolledSubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
}
