namespace DataAccess_Layer.Models;

public class AssignmentAiGradingPreferenceResponseDTO
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public string? DoctorInstructions { get; set; }
    public long? ModelAnswerFileId { get; set; }

    // NEW — file metadata
    public string? FileName { get; set; }
    public long SizeInBytes { get; set; }
    public string? WebViewLink { get; set; }
    public string? MimeType { get; set; }
}
