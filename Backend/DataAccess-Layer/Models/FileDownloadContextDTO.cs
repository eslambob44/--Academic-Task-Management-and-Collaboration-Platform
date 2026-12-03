namespace DataAccess_Layer.Models;

public class FileDownloadContextDTO
{
    public long FileId { get; set; }
    public string DriveFileId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long EnrolledSubjectId { get; set; }
}
