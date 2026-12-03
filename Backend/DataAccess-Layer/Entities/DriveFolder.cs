namespace DataAccess_Layer.Entities;

public class DriveFolder
{
    public long Id { get; set; }
    public string UploadId { get; set; } = string.Empty;
    public string DriveFolderId { get; set; } = string.Empty;
    public long EnrolledSubjectId { get; set; }
    public FolderPurpose Purpose { get; set; }
    public string? Name { get; set; }
    public bool IsUsed { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public EnrolledSubject? EnrolledSubject { get; set; }
    public ICollection<FileRecord> Files { get; set; } = new List<FileRecord>();
}
