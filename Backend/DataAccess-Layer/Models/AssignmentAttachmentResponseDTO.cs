namespace DataAccess_Layer.Models;

public class AssignmentAttachmentResponseDTO
{
    public long FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public string MimeType { get; set; } = string.Empty;
    public DateTime UploadedAtUtc { get; set; }
    public string WebViewLink { get; set; } = string.Empty;
}
