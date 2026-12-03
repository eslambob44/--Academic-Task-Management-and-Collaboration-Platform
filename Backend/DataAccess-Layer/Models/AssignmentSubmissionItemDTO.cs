namespace DataAccess_Layer.Models;

public class AssignmentSubmissionItemDTO
{
    public long StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentCardId { get; set; } = string.Empty;
    public long? SubmissionId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public decimal? Grade { get; set; }
    public AssignmentSubmissionGradingState GradingState { get; set; }
}
