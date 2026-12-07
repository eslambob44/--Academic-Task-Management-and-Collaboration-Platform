using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

public class StudentAssignmentListItemDTO
{
    public long AssignmentId { get; set; }
    public long EnrolledSubjectId { get; set; }
    public string AssignmentName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public DateTime DeadlineUtc { get; set; }
    public decimal MaxGrade { get; set; }
    public StudentAssignmentStatus Status { get; set; }
    public List<AssignmentAttachmentResponseDTO>? SubmissionAttachments { get; set; }
    public decimal? Grade { get; set; }
    public string? Feedback { get; set; }
}