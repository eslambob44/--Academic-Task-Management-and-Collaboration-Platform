namespace DataAccess_Layer.Models;

public class AiAnswerFileDTO
{
    public long FileId { get; set; }
    public required string FileName { get; set; }
    public required string MimeType { get; set; }
    public long SizeInBytes { get; set; }
    public required string WebViewLink { get; set; }
    public required string ContentBase64 { get; set; }
}
