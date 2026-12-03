namespace DataAccess_Layer.Models;

public class AssignmentSubmissionCursorPosition
{
    public const int SubmittedBucket = 0;
    public const int NotSubmittedBucket = 1;

    public int Bucket { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public long SubmissionId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public long StudentId { get; set; }
}
