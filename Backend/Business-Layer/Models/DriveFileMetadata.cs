namespace Business_Layer.Models;

public class DriveFileMetadata
{
    public string DriveFileId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public string WebViewLink { get; set; } = string.Empty;
    public DateTime UploadedAtUtc { get; set; }
}
