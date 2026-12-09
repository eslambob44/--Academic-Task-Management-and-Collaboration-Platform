namespace DataAccess_Layer.Models;

public class AiSubmissionTargetDTO
{
    public long SubmissionId { get; set; }
    public long StudentId { get; set; }
    public required string StudentName { get; set; }
}
