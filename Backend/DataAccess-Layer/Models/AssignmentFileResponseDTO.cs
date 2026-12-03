namespace DataAccess_Layer.Models;

public class AssignmentFileResponseDTO
{
    public long FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public string WebViewLink { get; set; } = string.Empty;
}
