namespace Business_Layer.Models;

public class DriveUploadResult
{
    public string FolderId { get; set; } = string.Empty;
    public IReadOnlyList<DriveFileMetadata> Files { get; set; } = Array.Empty<DriveFileMetadata>();
}
