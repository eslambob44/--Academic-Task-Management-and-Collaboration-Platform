using DataAccess_Layer.Entities;

namespace Business_Layer.Models;

public class CreateAssignmentRequest
{
    public long EnrolledSubjectId { get; set; }
    public string? UploadId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
}
