namespace DataAccess_Layer.Models;

public class CreateAiGradingPreferenceRequest
{
    public string? DoctorInstructions { get; set; }
    public long? ModelAnswerFileId { get; set; }
}
