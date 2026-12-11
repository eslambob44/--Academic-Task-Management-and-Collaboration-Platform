namespace DataAccess_Layer.Models;

public class AssignmentAiGradingJobResponseDTO
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public int Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int SubmissionGradesCount { get; set; }
    public string? ErrorMessage { get; set; }
}