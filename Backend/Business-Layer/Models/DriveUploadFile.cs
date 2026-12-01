namespace Business_Layer.Models;

public class DriveUploadFile
{
    public string FileName { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public Stream Content { get; set; } = Stream.Null;
}
