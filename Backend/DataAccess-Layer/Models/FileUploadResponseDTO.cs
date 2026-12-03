namespace DataAccess_Layer.Models;

public class FileUploadResponseDTO
{
    public string UploadId { get; set; } = string.Empty;
    public string DriveFolderId { get; set; } = string.Empty;
    public long FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public string WebViewLink { get; set; } = string.Empty;
    public int FileCount { get; set; }
}
