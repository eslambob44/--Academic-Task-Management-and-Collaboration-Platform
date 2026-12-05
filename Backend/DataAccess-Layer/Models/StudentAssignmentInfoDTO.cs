using System.Text.Json.Serialization;
using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Models;

public class StudentAssignmentInfoDTO
{
    public long AssignmentId { get; set; }
    public string AssignmentName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public List<AssignmentAttachmentResponseDTO> Attachments { get; set; } = new();
}