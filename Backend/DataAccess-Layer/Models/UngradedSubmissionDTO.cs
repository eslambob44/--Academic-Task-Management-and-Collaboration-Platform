namespace DataAccess_Layer.Models;

public class UngradedSubmissionDTO
{
    public long SubmissionId { get; set; }
    public long StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string FolderId { get; set; } = string.Empty;
}