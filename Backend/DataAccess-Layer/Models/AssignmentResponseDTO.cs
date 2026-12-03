using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Models;

public class AssignmentResponseDTO
{
    public long Id { get; set; }
    public long EnrolledSubjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public string? DriveFolderId { get; set; }
    public long? AddedDoctorId { get; set; }
    public long? AddedLeaderId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<AssignmentFileResponseDTO> Files { get; set; } = new();
}
