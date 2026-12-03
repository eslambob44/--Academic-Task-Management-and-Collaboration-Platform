using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Models;

public class AssignmentInfoResponseDTO
{
    public long Id { get; set; }
    public long EnrolledSubjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public AssignmentGradingStatus GradingStatus { get; set; }
    public List<AssignmentAttachmentResponseDTO> Attachments { get; set; } = new();
}
