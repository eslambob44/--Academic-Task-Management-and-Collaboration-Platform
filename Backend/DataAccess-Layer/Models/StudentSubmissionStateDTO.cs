using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

public class StudentSubmissionStateDTO
{
    public long AssignmentId { get; set; }
    public long EnrolledSubjectId { get; set; }
    public long? SubmissionId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public decimal? Grade { get; set; }
    public string? Feedback { get; set; }
    public AssignmentSubmissionGradingState GradingState { get; set; }
    public List<AssignmentAttachmentResponseDTO> Files { get; set; } = new();
}
