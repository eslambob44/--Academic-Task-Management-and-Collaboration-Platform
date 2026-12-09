namespace DataAccess_Layer.Entities;

public class AssignmentSubmission
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public long StudentId { get; set; }
    public string FolderId { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; }
    public decimal? Grade { get; set; }
    public string? Feedback { get; set; }
    public long? DoctorId { get; set; }

    public Guid? AiGradingRequestId { get; set; }
    public DateTime? AiGradedAtUtc { get; set; }

    public Assignment? Assignment { get; set; }
    public Student? Student { get; set; }
    public Doctor? Doctor { get; set; }
    public DriveFolder? DriveFolder { get; set; }
}
