using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

public class AssignmentSubmissionDetailDTO
{
    public long StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentCardId { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public long? SubmissionId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public decimal? Grade { get; set; }
    public string? Feedback { get; set; }
    public AssignmentSubmissionGradingState GradingState { get; set; }
    public List<AssignmentAttachmentResponseDTO> Files { get; set; } = new();

    [JsonIgnore]
    public long EnrolledSubjectId { get; set; }

    [JsonIgnore]
    public decimal MaxGrade { get; set; }

    [JsonIgnore]
    public string? DriveFolderId { get; set; }
}
