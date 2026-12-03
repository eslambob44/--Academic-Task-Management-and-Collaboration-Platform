using DataAccess_Layer.Entities;

namespace Business_Layer.Models;

public class UpdateAssignmentRequest
{
    public string? Description { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
}
