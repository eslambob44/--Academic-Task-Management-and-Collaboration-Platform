namespace DataAccess_Layer.Models;

public class AssignmentAiGradingPreferenceResponseDTO
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public string? DoctorInstructions { get; set; }
    public long? ModelAnswerFileId { get; set; }
}
