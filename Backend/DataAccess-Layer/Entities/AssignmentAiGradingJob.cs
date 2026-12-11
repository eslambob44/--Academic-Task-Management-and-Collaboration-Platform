namespace DataAccess_Layer.Entities;

public class AssignmentAiGradingJob
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public AiGradingJobStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int SubmissionGradesCount { get; set; }
    public string? ErrorMessage { get; set; }

    public Assignment? Assignment { get; set; }
}