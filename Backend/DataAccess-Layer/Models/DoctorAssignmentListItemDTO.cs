using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Models;

public class DoctorAssignmentListItemDTO
{
    public long AssignmentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public SubmissionType SubmissionType { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public decimal MaxGrade { get; set; }
    public int SubmittedStudentsCount { get; set; }
    public int AcceptedStudentsCount { get; set; }
    public AssignmentGradingStatus GradingStatus { get; set; }
}
