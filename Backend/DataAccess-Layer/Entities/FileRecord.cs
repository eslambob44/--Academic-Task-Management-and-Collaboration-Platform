namespace DataAccess_Layer.Entities;

public class FileRecord
{
    public long Id { get; set; }
    public string DriveFileId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public string WebViewLink { get; set; } = string.Empty;
    public DateTime UploadedAtUtc { get; set; }
    public bool Used { get; set; }
    public long DriveFolderId { get; set; }

    public DriveFolder? DriveFolder { get; set; }
}
