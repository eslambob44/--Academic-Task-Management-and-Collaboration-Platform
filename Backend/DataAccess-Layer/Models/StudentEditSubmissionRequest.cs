namespace DataAccess_Layer.Models;

public class StudentEditSubmissionRequest
{
    public string? UploadId { get; set; }
    public List<long>? FileIdsToRemove { get; set; }
}