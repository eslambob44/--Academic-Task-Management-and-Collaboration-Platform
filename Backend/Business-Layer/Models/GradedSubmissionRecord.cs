namespace Business_Layer.Models;

public class GradedSubmissionRecord
{
    public string StudentName { get; set; } = string.Empty;
    public long StudentId { get; set; }
    public decimal Grade { get; set; }
    public string Feedback { get; set; } = string.Empty;
    public DateTime GradedAtUtc { get; set; }
}