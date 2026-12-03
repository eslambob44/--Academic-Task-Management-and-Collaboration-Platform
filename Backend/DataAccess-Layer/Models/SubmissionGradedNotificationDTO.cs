namespace DataAccess_Layer.Models;

public class SubmissionGradedNotificationDTO
{
    public long SubmissionId { get; set; }
    public string StudentEmail { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public decimal Grade { get; set; }
    public decimal MaxGrade { get; set; }
    public string? Feedback { get; set; }
}
