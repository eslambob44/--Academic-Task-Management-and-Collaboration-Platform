namespace Business_Layer.Models;

public class GraderFile
{
    public required string FileName { get; set; }
    public required string MimeType { get; set; }
    public required byte[] Content { get; set; }
}
